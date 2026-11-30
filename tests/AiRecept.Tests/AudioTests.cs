using AiRecept.Audio;
using AiRecept.Config;
using AiRecept.Rendering;

namespace AiRecept.Tests;

public class ReelTimingTests
{
    private static readonly double[] Planned = { 3.2, 3.2, 3.4, 3.4, 3.4 };

    [Fact]
    public void Cuts_land_on_the_beat_and_stay_close_to_the_plan()
    {
        var t = ReelTiming.OnTheBeat(Planned, 30);
        Assert.True(t.OnBeat);
        Assert.InRange(t.Bpm, 100, 150);
        for (int i = 0; i < t.Scenes; i++)
        {
            Assert.InRange(Math.Abs(t.Duration(i) - Planned[i]), 0, ReelTiming.MaxNudge + 1 / 30.0);
            var beats = t.Start(i) / t.Beat;
            Assert.InRange(Math.Abs(beats - Math.Round(beats)) * t.Beat, 0, 0.5 / 30 + 1e-6); // half a frame
        }
    }

    [Fact]
    public void Scenes_cover_every_frame_exactly_once()
    {
        var t = ReelTiming.OnTheBeat(Planned, 30);
        var frames = Enumerable.Range(0, t.TotalFrames).GroupBy(t.SceneAt).OrderBy(g => g.Key).Select(g => g.Count() / 30.0).ToArray();
        Assert.Equal(t.Scenes, frames.Length);
        for (int i = 0; i < t.Scenes; i++) Assert.Equal(t.Duration(i), frames[i], 6);
    }

    [Fact]
    public void Exact_timing_keeps_the_planned_durations()
    {
        var t = ReelTiming.Exact(new[] { 1.5, 2.0, 4.1 }, 30);
        Assert.False(t.OnBeat);
        Assert.Equal(new[] { 1.5, 2.0, 4.1 }, new[] { t.Duration(0), t.Duration(1), t.Duration(2) }.Select(d => Math.Round(d, 2)));
    }

    [Fact]
    public void Entrance_animation_continues_through_the_cut()
    {
        // the fade-in of scene 1 ends exactly where its own frames start – otherwise elements flash and disappear
        Assert.Equal(0, ReelRenderer.SceneTime(1, -0.35), 6);
        Assert.Equal(0.35, ReelRenderer.SceneTime(1, 0), 6);
        Assert.True(ReelRenderer.SceneTime(0, 0) > 0.5); // the hook is already visible in the first frame
    }
}

public class SoundtrackTests
{
    private static readonly ReelTiming Timing = ReelTiming.OnTheBeat(new[] { 3.2, 3.2, 3.4, 3.4, 3.4 }, 30);
    private static readonly Lazy<Bus> Festive = new(() => Soundtrack.Compose(Timing, festive: true, -14));
    private static readonly Lazy<Bus> Neutral = new(() => Soundtrack.Compose(Timing, festive: false, -14));

    private static Bus Track(bool festive) => (festive ? Festive : Neutral).Value;
    private static double Peak(Bus b, int from, int count) => Enumerable.Range(from, count).Max(i => Math.Max(Math.Abs(b.L[i]), Math.Abs(b.R[i])));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Has_the_length_of_the_video_and_the_target_loudness(bool festive)
    {
        var b = Track(festive);
        Assert.Equal((int)Math.Round(Timing.Total * Bus.Rate), b.Length);
        Assert.InRange(Mastering.Loudness(b), -14.3, -13.7);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Every_second_is_audible_nothing_clips_and_the_end_is_silent(bool festive)
    {
        var b = Track(festive);
        for (int s = 0; s < (int)Timing.Total; s++) Assert.True(Peak(b, s * Bus.Rate, Bus.Rate) > 0.1, $"tišina u {s}. sekundi");
        Assert.True(Peak(b, 0, b.Length) <= Math.Pow(10, -1.8 / 20) + 1e-6);
        Assert.True(Peak(b, b.Length - 48, 48) < 0.002);
        Assert.True(Math.Abs(b.L.Average()) < 0.001); // no DC offset
    }

    [Fact]
    public void Is_deterministic()
    {
        var again = Soundtrack.Compose(Timing, festive: true, -14);
        Assert.True(Festive.Value.L.AsSpan().SequenceEqual(again.L) && Festive.Value.R.AsSpan().SequenceEqual(again.R));
    }

    [Fact]
    public void Stays_stereo_but_survives_a_mono_phone_speaker()
    {
        var b = Festive.Value;
        double mid = 0, side = 0;
        for (int i = 0; i < b.Length; i++)
        {
            mid += Math.Pow(b.L[i] + b.R[i], 2);
            side += Math.Pow(b.L[i] - b.R[i], 2);
        }
        Assert.InRange(side / mid, 0.001, 0.5);
    }

    [Fact]
    public void Loudness_meter_matches_the_reference_tone()
    {
        // EBU Tech 3341, case 1: stereo 1 kHz sine at −23 dBFS measures −23 LUFS
        var b = new Bus(Bus.Rate * 5);
        for (int i = 0; i < b.Length; i++)
        {
            var v = Math.Pow(10, -23 / 20.0) * Math.Sin(2 * Math.PI * 1000 * i / Bus.Rate);
            b.Add(i, v, v);
        }
        Assert.InRange(Mastering.Loudness(b), -23.1, -22.9);
    }
}

public class AudioProbeTests
{
    private const string Log = """
          Stream #0:0[0x1](und): Video: h264 (High) (avc1 / 0x31637661), yuv420p(progressive), 1080x1920, 4255 kb/s, 30 fps
          Stream #0:1[0x2](und): Audio: aac (LC) (mp4a / 0x6134706D), 48000 Hz, stereo, fltp, 200 kb/s (default)
        [Parsed_ebur128_0 @ 000001] t: 16.5  TARGET:-23 LUFS    M: -18.5 S: -15.1     I: -15.9 LUFS       LRA:   1.6 LU
        [Parsed_ebur128_0 @ 000001] Summary:

          Integrated loudness:
            I:         -14.1 LUFS
            Threshold: -24.1 LUFS

          Loudness range:
            LRA:         1.6 LU
            Threshold: -34.0 LUFS

          True peak:
            Peak:       -1.5 dBFS
        """;

    private static readonly VideoConfig Cfg = new();

    [Fact]
    public void Reads_codec_loudness_and_peak_from_the_summary()
    {
        var r = AudioProbe.Parse(Log);
        Assert.Equal(new AudioReport(true, "aac", 48000, "stereo", -14.1, -1.5), r);
        Assert.Equal("AAC stereo 48 kHz, −14,1 LUFS, vršna razina −1,5 dBTP", r.Summary.Replace('-', '−'));
        Assert.Empty(AudioProbe.Check(r, Cfg));
    }

    [Fact]
    public void Reel_without_sound_is_a_blocker()
    {
        var r = AudioProbe.Parse("Stream map '' matches no streams.");
        Assert.False(r.HasAudio);
        Assert.Equal("blocker", Assert.Single(AudioProbe.Check(r, Cfg)).Severity);
        Assert.Empty(AudioProbe.Check(r, new VideoConfig { Audio = false })); // switched off on purpose
    }

    [Theory]
    [InlineData(-60, -50, "blocker")] // practically silent
    [InlineData(-20, -6, "minor")]    // too quiet
    [InlineData(-14, 0.2, "minor")]   // peaks too high
    public void Wrong_levels_are_reported(double lufs, double peak, string severity)
    {
        var issue = Assert.Single(AudioProbe.Check(new AudioReport(true, "aac", 48000, "stereo", lufs, peak), Cfg));
        Assert.Equal(severity, issue.Severity);
        Assert.Equal("audio", issue.Check);
    }
}
