namespace AiRecept.Audio;

/// <summary>
/// Original instrumental track composed for one reel (no samples, no third-party music, no AI key). The arrangement
/// follows the scenes: a light intro under the hook, full groove in the middle, a riser into the last scene and a
/// closing chord under the call to action. Every cut gets a whoosh that peaks exactly on the cut.
/// </summary>
public static class Soundtrack
{
    /// <summary>Stems in mixing order; exposed so that tests can check the balance of the mix.</summary>
    public enum Stem { Kick, Clap, Bells, Keys, Pad, Bass, Shaker, Effects }

    // C – Am – F – G, voiced for smooth voice leading
    private static readonly int[][] Chords = { new[] { 60, 64, 67 }, new[] { 57, 60, 64 }, new[] { 57, 60, 65 }, new[] { 59, 62, 67 } };
    private static readonly int[] Roots = { 48, 45, 41, 43 };
    private const int Tonic = 0, Subdominant = 2, Dominant = 3;

    // two four-bar phrases in eighth notes (0 = rest), written for this recipe
    private static readonly int[][] Melody =
    {
        new[] { 79, 0, 84, 86, 88, 0, 86, 84 }, new[] { 81, 0, 84, 88, 86, 0, 84, 0 },
        new[] { 81, 0, 84, 89, 88, 0, 84, 81 }, new[] { 83, 0, 86, 91, 89, 0, 86, 83 },
        new[] { 88, 0, 91, 88, 84, 0, 86, 88 }, new[] { 84, 0, 88, 84, 81, 0, 83, 84 },
        new[] { 81, 84, 89, 0, 88, 0, 86, 84 }, new[] { 86, 0, 83, 86, 91, 0, 89, 86 },
    };
    private static readonly int[] Cadence = { 88, 0, 91, 0, 96, 0, 91, 88 };
    private static readonly bool[] BassRhythm = { true, false, false, true, true, false, true, false };

    private static readonly IReadOnlyDictionary<Stem, (double Gain, double Room)> Balance = new Dictionary<Stem, (double, double)>
    {
        [Stem.Kick] = (0.60, 0.00),
        [Stem.Clap] = (1.15, 0.16),
        [Stem.Bells] = (0.62, 0.30),
        [Stem.Keys] = (0.80, 0.14),
        [Stem.Pad] = (0.22, 0.20),
        [Stem.Bass] = (0.58, 0.00),
        [Stem.Shaker] = (0.95, 0.12),
        [Stem.Effects] = (0.75, 0.24),
    };

    /// <summary>Composes, mixes and masters the track. <paramref name="festive"/> adds sleigh bells and a music box.</summary>
    public static Bus Compose(ReelTiming timing, bool festive, double targetLufs)
    {
        var stems = Arrange(timing, festive, out var kicks);
        var mix = new Bus(Samples(timing));
        var room = new Bus(mix.Length);
        var duck = Ducking(mix.Length, kicks);
        foreach (var (stem, bus) in stems)
        {
            var (gain, send) = Balance[stem];
            mix.Mix(bus, gain, stem is Stem.Pad or Stem.Keys or Stem.Bass ? duck : null);
            if (send > 0) room.Mix(bus, gain * send);
        }
        mix.Mix(Reverb.Process(room), 1);
        Mastering.Master(mix, targetLufs);
        return mix;
    }

    private static int Samples(ReelTiming timing) => (int)Math.Round(timing.Total * Bus.Rate);

    /// <summary>The unmixed instruments (before ducking, room and mastering).</summary>
    public static IReadOnlyDictionary<Stem, Bus> Arrange(ReelTiming timing, bool festive, out List<double> kicks)
    {
        var s = Enum.GetValues<Stem>().ToDictionary(x => x, _ => new Bus(Samples(timing)));
        var hits = kicks = new List<double>();
        double beat = timing.Beat, eighth = beat / 2, bar = beat * 4, finale = timing.Start(timing.Scenes - 1);
        var bars = Math.Max(2, (int)Math.Round(timing.Total / bar));
        var lastBar = bars - 1;
        var finaleBar = Math.Clamp((int)Math.Round(finale / bar), 1, lastBar);
        var introBars = Math.Min((int)Math.Round((timing.Scenes > 1 ? timing.Start(1) : 0) / bar), finaleBar - 1);

        void Kick(double t, double gain)
        {
            Synth.Kick(s[Stem.Kick], t, gain);
            hits.Add(t);
        }

        for (int b = 0; b < lastBar; b++)
        {
            var t = b * bar;
            var chord = b >= finaleBar ? ((b - finaleBar) % 2 == 0 ? Tonic : Subdominant) : b == finaleBar - 1 ? Dominant : b % 4;
            var notes = Chords[chord];
            bool intro = b < introBars, build = b == finaleBar - 1 && !intro;

            foreach (var n in notes) Synth.Pad(s[Stem.Pad], t, bar + 0.2, n, 0.10);

            var melody = b == finaleBar ? Cadence : Melody[b % 8];
            for (int e = 0; e < 8; e++)
            {
                var te = t + e * eighth;
                var accent = e % 2 == 0;
                if (melody[e] > 0)
                {
                    var velocity = (e == 0 ? 1.0 : accent ? 0.85 : 0.72) * (festive ? 0.30 : 0.40);
                    if (festive) Synth.Bell(s[Stem.Bells], te, melody[e], velocity, e % 4 < 2 ? -0.2 : 0.2);
                    else Synth.Keys(s[Stem.Bells], te, eighth * 1.6, melody[e] - 12, velocity, e % 4 < 2 ? -0.2 : 0.2);
                }
                if (festive) Synth.Sleigh(s[Stem.Shaker], te, accent ? 0.075 : 0.045, b * 8 + e);
                if (!intro && !accent) Synth.Hat(s[Stem.Shaker], te, 0.30, b * 8 + e);
                if (!intro && BassRhythm[e]) Synth.Bass(s[Stem.Bass], te, eighth * (e == 0 ? 2.6 : 1.5), Roots[chord], e == 0 ? 0.42 : 0.34);
                if (!intro && !accent)
                    for (int k = 0; k < notes.Length; k++)
                        Synth.Keys(s[Stem.Keys], te, eighth * 1.1, notes[k], 0.13, (k - 1) * 0.35);
            }
            if (intro)
            {
                Synth.Bass(s[Stem.Bass], t, beat * 2, Roots[chord], 0.36);
                Synth.Bass(s[Stem.Bass], t + 2 * beat, beat * 2, Roots[chord], 0.32);
                for (int k = 0; k < notes.Length; k++) Synth.Keys(s[Stem.Keys], t + k * 0.012, bar, notes[k], 0.15, (k - 1) * 0.35);
            }

            Kick(t, 0.85);
            Kick(t + 2 * beat, intro ? 0.6 : 0.8);
            if (!intro)
            {
                if (b % 2 == 1) Kick(t + 5 * eighth, 0.5);
                Synth.Clap(s[Stem.Clap], t + beat, 0.5, b * 4);
                Synth.Clap(s[Stem.Clap], t + 3 * beat, 0.5, b * 4 + 1);
            }
            if (build)
            {
                // clap roll with a crescendo into the last scene
                for (int k = 0; k < 4; k++) Synth.Clap(s[Stem.Clap], t + 3 * beat + k * eighth / 2, 0.2 + 0.09 * k, 400 + k);
                Synth.Whoosh(s[Stem.Effects], t + bar, bar, 0.12, 0.35, 90);
            }
        }

        // opening: hit, crash and a quick run up the chord
        Synth.Impact(s[Stem.Effects], 0, 0.55);
        Synth.Crash(s[Stem.Effects], 0, 0.10, 0.45, 1);
        Run(s[Stem.Bells], 0.0, 0.055, festive);

        for (int i = 1; i < timing.Scenes; i++)
        {
            var cut = timing.Start(i);
            Synth.Whoosh(s[Stem.Effects], cut, 0.40, 0.28, 0.55, i);
            if (i == timing.Scenes - 1) Synth.Impact(s[Stem.Effects], cut, 0.45);
            Synth.Crash(s[Stem.Effects], cut, i == 1 || i == timing.Scenes - 1 ? 0.10 : 0.05, 0.35, 10 + i);
            Synth.Bell(s[Stem.Bells], cut, 96, 0.12, 0.35);
            Synth.Bell(s[Stem.Bells], cut + 0.07, 103, 0.08, -0.35);
        }

        // closing chord, left ringing under the call to action
        var end = lastBar * bar;
        Kick(end, 0.9);
        Synth.Impact(s[Stem.Effects], end, 0.5);
        Synth.Crash(s[Stem.Effects], end, 0.08, 0.5, 2);
        Synth.Bass(s[Stem.Bass], end, Math.Max(0.4, timing.Total - end), Roots[Tonic], 0.42);
        foreach (var n in Chords[Tonic])
        {
            Synth.Pad(s[Stem.Pad], end, Math.Max(0.6, timing.Total - end), n, 0.11);
            Synth.Keys(s[Stem.Keys], end, Math.Max(0.4, timing.Total - end), n, 0.2, (n - 64) * 0.08);
            Synth.Bell(s[Stem.Bells], end, n + 12, 0.2, (n - 64) * 0.08, 0.8);
        }
        Synth.Bell(s[Stem.Bells], end, 96, 0.22, 0, 0.8);
        if (festive) Synth.Sleigh(s[Stem.Shaker], end, 0.1, 999);
        return s;
    }

    private static void Run(Bus bells, double t, double step, bool festive)
    {
        var notes = new[] { 72, 76, 79, 84, 88, 91, 96 };
        for (int i = 0; i < notes.Length; i++)
            if (festive) Synth.Bell(bells, t + i * step, notes[i], 0.10 + 0.012 * i, -0.6 + 0.2 * i);
            else Synth.Keys(bells, t + i * step, 0.4, notes[i] - 12, 0.08, -0.6 + 0.2 * i);
    }

    /// <summary>Gentle side-chain: pad, keys and bass step back for a moment on every kick.</summary>
    private static double[] Ducking(int samples, List<double> kicks)
    {
        var env = new double[samples];
        Array.Fill(env, 1);
        foreach (var t in kicks)
        {
            int s0 = (int)Math.Round(t * Bus.Rate), n = (int)(0.6 * Bus.Rate);
            for (int i = 0; i < n && s0 + i < samples; i++)
            {
                var x = i / (double)Bus.Rate;
                env[s0 + i] = Math.Min(env[s0 + i], 1 - 0.42 * Math.Min(1, x / 0.004) * Math.Exp(-x / 0.11));
            }
        }
        return env;
    }
}
