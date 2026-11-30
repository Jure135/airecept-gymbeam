using System.Diagnostics;
using System.Globalization;
using AiRecept.Audio;
using AiRecept.Config;
using AiRecept.Core;
using AiRecept.Models;
using SkiaSharp;

namespace AiRecept.Rendering;

/// <summary>
/// Turns a reel/story PostSpec into an MP4 (1080×1920, H.264 + AAC): every scene is rendered frame by frame with
/// staggered entrance animations and a slow push-in, scenes are joined with short cross-fades that end on the beat
/// of the soundtrack, and the raw frames are piped straight into ffmpeg. No stock footage or music, no generated
/// people – only brand assets and sound composed in code.
/// </summary>
public static class ReelRenderer
{
    /// <summary>Length of the cross-fade between scenes (seconds).</summary>
    private const double Fade = 0.35;
    /// <summary>The opening scene starts this far into its entrance, so the hook is readable from the first frame.</summary>
    private const double OpeningLead = 0.7;

    public static bool FfmpegAvailable(VideoConfig cfg)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(cfg.FfmpegPath, "-version")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            if (p is null) return false;
            p.WaitForExit(10_000);
            return p.ExitCode == 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Planned duration from the spec; the rendered one may differ slightly so that cuts land on the beat.</summary>
    public static double SceneDuration(SlideSpec s) => s.DurationSeconds is >= 1.5 and <= 8 ? s.DurationSeconds : 3.2;

    public static async Task<bool> RenderAsync(SlideRenderer renderer, PostSpec post, IReadOnlyList<SKImage?> aiBackgrounds,
        string outPath, VideoConfig cfg, Logger log, CancellationToken ct)
    {
        if (!cfg.Enabled) return false;
        if (!FfmpegAvailable(cfg))
        {
            log.Warn("ffmpeg nije dostupan – reel će biti isporučen kao niz kadrova (PNG) bez MP4.");
            return false;
        }

        var sw = Stopwatch.StartNew();
        var planned = post.Slides.Select(SceneDuration).ToArray();
        var scenes = post.Slides.Select((s, i) =>
        {
            var ai = i < aiBackgrounds.Count ? aiBackgrounds[i] : null;
            var bg = renderer.RenderBackground(post, s, ai);
            return new SceneArt(bg, SKBitmap.FromImage(bg), SlideRenderer.EffectiveBackground(s, ai));
        }).ToList();

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
        // reel.mp4 exists only while it is complete and current: encoded under a temporary name, renamed at the end
        if (File.Exists(outPath)) File.Delete(outPath);
        string part = Path.ChangeExtension(outPath, ".part.mp4"), composedTrack = Path.ChangeExtension(outPath, ".part.wav");
        try
        {
            var timing = ReelTiming.Exact(planned, cfg.Fps);
            var ownTrack = OwnTrack(cfg, log);
            string? error = null;
            if (!cfg.Audio || ownTrack is not null)
                error = await EncodeAsync(renderer, post, scenes, timing, ownTrack, composed: false, part, cfg, ct);
            if (ownTrack is not null && error is not null)
                log.Warn($"Vlastita podloga se ne može upotrijebiti ({error.Split('\n')[0].Trim()}) – koristi se podloga složena u kodu.");

            var compose = cfg.Audio && (ownTrack is null || error is not null);
            if (compose)
            {
                timing = ReelTiming.OnTheBeat(planned, cfg.Fps);
                Mastering.WriteWav(composedTrack, Soundtrack.Compose(timing, scenes.Any(s => s.Style == BackgroundStyle.Festive), cfg.LoudnessLufs));
                error = await EncodeAsync(renderer, post, scenes, timing, composedTrack, composed: true, part, cfg, ct);
            }
            if (error is not null)
            {
                log.Warn($"ffmpeg greška: {error}");
                return false;
            }
            File.Move(part, outPath);
            var sound = !cfg.Audio ? "bez zvuka" : compose ? $"originalna podloga, {timing.Bpm:0} BPM" : "vlastita podloga";
            log.Ok($"Reel: {Path.GetFileName(outPath)} ({timing.Total:0.0} s, {timing.TotalFrames} kadrova, {sound}, {sw.Elapsed.TotalSeconds:0.0} s renderiranja).");
            return true;
        }
        finally
        {
            foreach (var temp in new[] { part, composedTrack })
                if (File.Exists(temp)) File.Delete(temp);
            foreach (var s in scenes) s.Dispose();
        }
    }

    /// <summary>True when the reel is rendered with the user's own track from Video:AudioPath.</summary>
    public static bool UsesOwnTrack(VideoConfig cfg) =>
        cfg.Audio && !string.IsNullOrWhiteSpace(cfg.AudioPath) && File.Exists(Path.GetFullPath(cfg.AudioPath));

    /// <summary>The user's own (licensed) track from Video:AudioPath, if it is configured and exists.</summary>
    private static string? OwnTrack(VideoConfig cfg, Logger log)
    {
        if (!cfg.Audio || string.IsNullOrWhiteSpace(cfg.AudioPath)) return null;
        var path = Path.GetFullPath(cfg.AudioPath);
        if (UsesOwnTrack(cfg)) return path;
        log.Warn($"Video:AudioPath ne postoji ({path}) – koristi se podloga složena u kodu.");
        return null;
    }

    private static ProcessStartInfo Ffmpeg(VideoConfig cfg, ReelTiming timing, string? track, bool composed, string outPath)
    {
        var inv = CultureInfo.InvariantCulture;
        var length = timing.Total.ToString("0.######", inv);
        var args = new List<string>
        {
            "-y", "-loglevel", "error",
            "-f", "rawvideo", "-pix_fmt", "rgba", "-s", $"{SlideRenderer.Width}x{SlideRenderer.StoryHeight}", "-r", cfg.Fps.ToString(inv), "-i", "-",
        };
        if (track is not null)
        {
            // an own track is looped to the length of the reel; the composed one already has it
            args.AddRange(composed ? new[] { "-i", track } : new[] { "-stream_loop", "-1", "-i", track });
            args.AddRange(new[] { "-map", "0:v:0", "-map", "1:a:0" });
            if (!composed)
            {
                var fadeStart = Math.Max(0, timing.Total - 0.8).ToString("0.###", inv);
                args.AddRange(new[] { "-af", $"loudnorm=I={cfg.LoudnessLufs.ToString(inv)}:TP=-1.5:LRA=11,afade=t=out:st={fadeStart}:d=0.8" });
            }
            args.AddRange(new[] { "-c:a", "aac", "-b:a", "192k", "-ar", "48000", "-ac", "2" });
        }
        else args.Add("-an");
        args.AddRange(new[]
        {
            "-c:v", "libx264", "-preset", "medium", "-crf", cfg.Crf.ToString(inv), "-pix_fmt", "yuv420p",
            "-t", length, "-movflags", "+faststart", outPath,
        });

        var psi = new ProcessStartInfo(cfg.FfmpegPath)
        {
            RedirectStandardInput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        return psi;
    }

    /// <summary>Renders all frames into ffmpeg. Returns ffmpeg's error text, or null when the file was written.</summary>
    private static async Task<string?> EncodeAsync(SlideRenderer renderer, PostSpec post, IReadOnlyList<SceneArt> scenes, ReelTiming timing,
        string? track, bool composed, string outPath, VideoConfig cfg, CancellationToken ct)
    {
        const int w = SlideRenderer.Width, h = SlideRenderer.StoryHeight;
        using var proc = Process.Start(Ffmpeg(cfg, timing, track, composed, outPath)) ?? throw new InvalidOperationException("ffmpeg se nije pokrenuo.");
        var errTask = proc.StandardError.ReadToEndAsync(ct);
        var stdin = proc.StandardInput.BaseStream;
        var info = new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        var buffer = new byte[w * h * 4];
        try
        {
            using var surface = SKSurface.Create(info);
            using var layer = SKSurface.Create(info);
            for (int f = 0; f < timing.TotalFrames; f++)
            {
                ct.ThrowIfCancellationRequested();
                var i = timing.SceneAt(f);
                var local = f / (double)timing.Fps - timing.Start(i);
                DrawScene(surface.Canvas, renderer, post, i, scenes[i], SceneTime(i, local));

                // cross-fade into the next scene; its entrance starts here and simply continues after the cut
                var into = local - (timing.Duration(i) - Fade);
                if (i < timing.Scenes - 1 && into > 0)
                {
                    layer.Canvas.Clear(SKColors.Transparent);
                    DrawScene(layer.Canvas, renderer, post, i + 1, scenes[i + 1], SceneTime(i + 1, into - Fade));
                    using var snap = layer.Snapshot();
                    using var p = new SKPaint { Color = SKColors.White.WithAlpha((byte)(255 * Math.Clamp(into / Fade, 0, 1))) };
                    surface.Canvas.DrawImage(snap, 0, 0, SKSamplingOptions.Default, p);
                }

                CopyPixels(surface, buffer);
                await stdin.WriteAsync(buffer, ct);
            }
            stdin.Close();
        }
        catch (IOException)
        {
            // ffmpeg stopped reading (e.g. unsupported codec) – its own message below says why
        }

        await proc.WaitForExitAsync(ct);
        var err = await errTask;
        return proc.ExitCode == 0 ? null : err.Trim();
    }

    /// <summary>Animation time of a scene at <paramref name="local"/> seconds after its cut (negative = during the fade-in).</summary>
    public static double SceneTime(int scene, double local) => local + (scene == 0 ? OpeningLead : Fade);

    /// <summary>Copies the RGBA frame into the reusable buffer (sync helper – spans are not allowed in async methods).</summary>
    private static void CopyPixels(SKSurface surface, byte[] buffer)
    {
        using var pixmap = surface.PeekPixels();
        pixmap.GetPixelSpan().CopyTo(buffer);
    }

    private static void DrawScene(SKCanvas canvas, SlideRenderer renderer, PostSpec post, int index, SceneArt art, double t)
    {
        // gentle background drift so the frame never looks frozen
        var drift = (float)Math.Min(1.0, t / 6.0);
        canvas.Save();
        var s = 1.0f + 0.025f * drift;
        canvas.Scale(s, s, SlideRenderer.Width / 2f, SlideRenderer.StoryHeight / 2f);
        canvas.DrawImage(art.Background, 0, 0, new SKSamplingOptions(SKFilterMode.Linear)); // smooth sub-pixel drift
        canvas.Restore();
        renderer.DrawForeground(canvas, post, post.Slides[index], art.Style, t, null, art.Pixels);
    }

    /// <summary>Background of one scene, with its pixels for the same contrast decisions as in the static slides.</summary>
    private sealed record SceneArt(SKImage Background, SKBitmap Pixels, BackgroundStyle Style) : IDisposable
    {
        public void Dispose()
        {
            Background.Dispose();
            Pixels.Dispose();
        }
    }
}
