using System.Diagnostics;
using AiRecept.Config;
using AiRecept.Core;
using AiRecept.Models;
using SkiaSharp;

namespace AiRecept.Rendering;

/// <summary>
/// Turns a reel/story PostSpec into an MP4 (1080×1920, H.264): every scene is rendered frame by frame with
/// staggered entrance animations and a slow push-in, scenes are joined with short cross-fades, and the
/// raw frames are piped straight into ffmpeg. No stock footage, no generated people – only brand assets.
/// </summary>
public static class ReelRenderer
{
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

        const int w = SlideRenderer.Width, h = SlideRenderer.StoryHeight;
        var fps = cfg.Fps;
        const double fade = 0.35;
        var durations = post.Slides.Select(SceneDuration).ToArray();
        var starts = new double[durations.Length];
        for (int i = 1; i < durations.Length; i++) starts[i] = starts[i - 1] + durations[i - 1];
        var total = durations.Sum();
        var frames = (int)Math.Round(total * fps);

        var backgrounds = post.Slides.Select((s, i) => renderer.RenderBackground(post, s, i < aiBackgrounds.Count ? aiBackgrounds[i] : null)).ToList();
        var styles = post.Slides.Select((s, i) => SlideRenderer.EffectiveBackground(s, i < aiBackgrounds.Count ? aiBackgrounds[i] : null)).ToList();

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
        var args = $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {w}x{h} -r {fps} -i - " +
                   $"-c:v libx264 -preset medium -crf {cfg.Crf} -pix_fmt yuv420p -movflags +faststart \"{outPath}\"";
        var psi = new ProcessStartInfo(cfg.FfmpegPath, args)
        {
            RedirectStandardInput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        var sw = Stopwatch.StartNew();
        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("ffmpeg se nije pokrenuo.");
        var errTask = proc.StandardError.ReadToEndAsync(ct);
        var stdin = proc.StandardInput.BaseStream;
        var info = new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        var buffer = new byte[w * h * 4];

        using (var surface = SKSurface.Create(info))
        using (var layer = SKSurface.Create(info))
        {
            for (int f = 0; f < frames; f++)
            {
                ct.ThrowIfCancellationRequested();
                var t = f / (double)fps;
                var i = Array.FindLastIndex(starts, s => s <= t + 1e-9);
                if (i < 0) i = 0;
                var local = t - starts[i];

                var canvas = surface.Canvas;
                DrawScene(canvas, renderer, post, i, backgrounds[i], styles[i], local);

                // cross-fade into the next scene
                var fadeStart = durations[i] - fade;
                if (i < durations.Length - 1 && local > fadeStart)
                {
                    var a = (float)((local - fadeStart) / fade);
                    layer.Canvas.Clear(SKColors.Transparent);
                    DrawScene(layer.Canvas, renderer, post, i + 1, backgrounds[i + 1], styles[i + 1], local - fadeStart);
                    using var snap = layer.Snapshot();
                    using var p = new SKPaint { Color = SKColors.White.WithAlpha((byte)(255 * Math.Clamp(a, 0, 1))) };
                    canvas.DrawImage(snap, 0, 0, p);
                }

                CopyPixels(surface, buffer);
                await stdin.WriteAsync(buffer, ct);
            }
        }

        stdin.Close();
        await proc.WaitForExitAsync(ct);
        var err = await errTask;
        foreach (var bg in backgrounds) bg.Dispose();
        if (proc.ExitCode != 0)
        {
            log.Warn($"ffmpeg greška: {err}");
            return false;
        }
        log.Ok($"Reel: {Path.GetFileName(outPath)} ({total:0.0} s, {frames} kadrova, {sw.Elapsed.TotalSeconds:0.0} s renderiranja).");
        return true;
    }

    /// <summary>Copies the RGBA frame into the reusable buffer (sync helper – spans are not allowed in async methods).</summary>
    private static void CopyPixels(SKSurface surface, byte[] buffer)
    {
        using var pixmap = surface.PeekPixels();
        pixmap.GetPixelSpan().CopyTo(buffer);
    }

    private static void DrawScene(SKCanvas canvas, SlideRenderer renderer, PostSpec post, int index, SKImage bg, BackgroundStyle style, double t)
    {
        // gentle background drift so the frame never looks frozen
        var drift = (float)Math.Min(1.0, t / 6.0);
        canvas.Save();
        var s = 1.0f + 0.025f * drift;
        canvas.Scale(s, s, SlideRenderer.Width / 2f, SlideRenderer.StoryHeight / 2f);
        canvas.DrawImage(bg, 0, 0);
        canvas.Restore();
        renderer.DrawForeground(canvas, post, post.Slides[index], style, t, null, null);
    }
}
