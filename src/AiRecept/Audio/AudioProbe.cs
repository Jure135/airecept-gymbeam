using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using AiRecept.Config;
using AiRecept.Review;

namespace AiRecept.Audio;

/// <summary>What is really inside the finished MP4 (measured with ffmpeg after encoding, not assumed).</summary>
public sealed record AudioReport(bool HasAudio, string Codec, int SampleRate, string Channels, double Lufs, double TruePeakDb)
{
    public static readonly AudioReport None = new(false, "", 0, "", double.NegativeInfinity, double.NegativeInfinity);

    public string Summary => HasAudio
        ? string.Create(CultureInfo.GetCultureInfo("hr-HR"), $"{Codec.ToUpperInvariant()} {Channels} {SampleRate / 1000.0:0.#} kHz, {Lufs:0.0} LUFS, vršna razina {TruePeakDb:0.0} dBTP")
        : "nema zvučnog zapisa";
}

/// <summary>Automatic check that a delivered reel has an audible, correctly levelled soundtrack.</summary>
public static partial class AudioProbe
{
    public static async Task<AudioReport> MeasureAsync(string file, VideoConfig cfg, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(cfg.FfmpegPath)
        {
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var a in new[] { "-hide_banner", "-nostats", "-nostdin", "-i", file, "-map", "0:a:0", "-af", "ebur128=peak=true", "-f", "null", "-" })
            psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("ffmpeg se nije pokrenuo.");
        var log = await p.StandardError.ReadToEndAsync(ct);
        await p.WaitForExitAsync(ct);
        return p.ExitCode == 0 ? Parse(log) : AudioReport.None;
    }

    /// <summary>Reads the stream line and the EBU R128 summary from ffmpeg's log.</summary>
    public static AudioReport Parse(string log)
    {
        var stream = StreamRx().Match(log);
        var summary = log.LastIndexOf("Summary:", StringComparison.Ordinal);
        if (!stream.Success || summary < 0) return AudioReport.None;
        var tail = log[summary..];
        return new AudioReport(true, stream.Groups["codec"].Value, int.Parse(stream.Groups["rate"].Value, CultureInfo.InvariantCulture),
            stream.Groups["channels"].Value, Number(LoudnessRx().Match(tail)), Number(PeakRx().Match(tail)));
    }

    /// <summary>Issues for the review: missing or silent sound is a blocker, wrong levels are minor.</summary>
    public static List<CheckIssue> Check(AudioReport r, VideoConfig cfg)
    {
        var issues = new List<CheckIssue>();
        void Add(string severity, string message) => issues.Add(new CheckIssue { Severity = severity, Check = "audio", Message = message });

        if (!cfg.Audio) return issues; // sound switched off on purpose
        if (!r.HasAudio) Add("blocker", "Reel nema zvučni zapis.");
        else if (r.Lufs < -40) Add("blocker", $"Zvuk reela praktički se ne čuje ({r.Summary}).");
        else
        {
            if (Math.Abs(r.Lufs - cfg.LoudnessLufs) > 2) Add("minor", $"Glasnoća reela odstupa od cilja {cfg.LoudnessLufs:0.#} LUFS ({r.Summary}).");
            if (r.TruePeakDb > -0.5) Add("minor", $"Vršna razina zvuka je previsoka ({r.Summary}).");
        }
        return issues;
    }

    private static double Number(Match m) =>
        m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : double.NegativeInfinity;

    [GeneratedRegex(@"Audio: (?<codec>\w+).*?, (?<rate>\d+) Hz, (?<channels>\w+)")]
    private static partial Regex StreamRx();

    [GeneratedRegex(@"\bI:\s*(-?[\d.]+) LUFS")]
    private static partial Regex LoudnessRx();

    [GeneratedRegex(@"\bPeak:\s*(-?[\d.]+) dBFS")]
    private static partial Regex PeakRx();
}
