namespace AiRecept.Audio;

/// <summary>Stereo mix bus.</summary>
public sealed class Bus
{
    public const int Rate = 48000;

    public Bus(int samples)
    {
        L = new double[samples];
        R = new double[samples];
    }

    public double[] L { get; }
    public double[] R { get; }
    public int Length => L.Length;

    public void Add(int i, double l, double r)
    {
        if ((uint)i >= (uint)L.Length) return;
        L[i] += l;
        R[i] += r;
    }

    /// <summary>Adds another bus, optionally scaled per sample.</summary>
    public void Mix(Bus other, double gain, double[]? envelope = null)
    {
        for (int i = 0; i < Length; i++)
        {
            var g = envelope is null ? gain : gain * envelope[i];
            L[i] += other.L[i] * g;
            R[i] += other.R[i] * g;
        }
    }
}

/// <summary>Second-order filter (RBJ cookbook, transposed direct form II).</summary>
public struct Biquad
{
    private double _b0, _b1, _b2, _a1, _a2, _z1, _z2;

    public static Biquad Raw(double b0, double b1, double b2, double a1, double a2) =>
        new() { _b0 = b0, _b1 = b1, _b2 = b2, _a1 = a1, _a2 = a2 };

    public static Biquad HighPass(double hz, double q = 0.7071)
    {
        var (cos, alpha) = Angles(hz, q);
        return Normalised((1 + cos) / 2, -(1 + cos), (1 + cos) / 2, 1 + alpha, -2 * cos, 1 - alpha);
    }

    public static Biquad LowPass(double hz, double q = 0.7071)
    {
        var (cos, alpha) = Angles(hz, q);
        return Normalised((1 - cos) / 2, 1 - cos, (1 - cos) / 2, 1 + alpha, -2 * cos, 1 - alpha);
    }

    public static Biquad BandPass(double hz, double q)
    {
        var (cos, alpha) = Angles(hz, q);
        return Normalised(alpha, 0, -alpha, 1 + alpha, -2 * cos, 1 - alpha);
    }

    private static (double Cos, double Alpha) Angles(double hz, double q)
    {
        var w = 2 * Math.PI * hz / Bus.Rate;
        return (Math.Cos(w), Math.Sin(w) / (2 * q));
    }

    private static Biquad Normalised(double b0, double b1, double b2, double a0, double a1, double a2) =>
        Raw(b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0);

    public double Process(double x)
    {
        var y = _b0 * x + _z1;
        _z1 = _b1 * x - _a1 * y + _z2;
        _z2 = _b2 * x - _a2 * y;
        return y;
    }
}

/// <summary>
/// Small set of synthesised instruments. Everything is computed from sines and seeded noise – no samples and no
/// third-party recordings, so the result has no licence and the same input always gives the same sound.
/// </summary>
public static class Synth
{
    private const int Rate = Bus.Rate;

    public static double Hz(int midi) => 440 * Math.Pow(2, (midi - 69) / 12.0);

    /// <summary>Equal-power panning, −1 (left) … 1 (right).</summary>
    private static (double L, double R) Pan(double p)
    {
        var a = (p + 1) * Math.PI / 4;
        return (Math.Cos(a) * Math.Sqrt(2), Math.Sin(a) * Math.Sqrt(2));
    }

    /// <summary>Runs a voice sample by sample with a click-free attack and release.</summary>
    private static void Voice(Bus bus, double start, double length, double pan, double attack, double release, Func<double, double> f)
    {
        var (gl, gr) = Pan(pan);
        int s0 = (int)Math.Round(start * Rate), n = (int)(length * Rate);
        for (int i = Math.Max(0, -s0); i < n && s0 + i < bus.Length; i++)
        {
            var t = i / (double)Rate;
            var v = f(t) * Math.Min(1, t / attack) * Math.Min(1, (length - t) / release);
            bus.Add(s0 + i, v * gl, v * gr);
        }
    }

    /// <summary>One exponentially decaying partial (two-pole resonator – cheap and free of aliasing).</summary>
    private static void Partial(Bus bus, double start, double hz, double decay, double gain, double pan)
    {
        if (hz > 17000) return;
        var (gl, gr) = Pan(pan);
        int s0 = (int)Math.Round(start * Rate), n = (int)(Math.Min(decay * 7, 4) * Rate);
        double w = 2 * Math.PI * hz / Rate, r = Math.Exp(-1 / (decay * Rate));
        double a = 2 * r * Math.Cos(w), b = -r * r, y1 = r * Math.Sin(w), y2 = 0;
        const double attack = 0.0012 * Rate, release = 0.005 * Rate;
        for (int i = 1; i < n && s0 + i < bus.Length; i++)
        {
            var v = gain * y1 * Math.Min(1, i / attack) * Math.Min(1, (n - i) / release);
            bus.Add(s0 + i, v * gl, v * gr);
            (y1, y2) = (a * y1 + b * y2, y1);
        }
    }

    /// <summary>Music box / glockenspiel: partials of a free bar (1 : 2.756 : 5.404).</summary>
    public static void Bell(Bus bus, double t, int midi, double gain, double pan = 0, double ring = 0.5)
    {
        var f = Hz(midi);
        Partial(bus, t, f, ring, gain, pan);
        Partial(bus, t, f * 1.0017, ring * 0.9, gain * 0.35, -pan);
        Partial(bus, t, f * 2.756, ring * 0.30, gain * 0.26, pan);
        Partial(bus, t, f * 5.404, ring * 0.11, gain * 0.10, pan);
    }

    /// <summary>A shake of sleigh bells: a few small high bells hit within ~30 ms.</summary>
    public static void Sleigh(Bus bus, double t, double gain, int seed)
    {
        var rnd = new Random(7000 + seed);
        for (int hit = 0; hit < 3; hit++)
        for (int k = 0; k < 4; k++)
            Partial(bus, t + hit * 0.013 + rnd.NextDouble() * 0.004, 3700 + rnd.NextDouble() * 5400,
                0.022 + rnd.NextDouble() * 0.045, gain * (0.5 + 0.5 * rnd.NextDouble()) * (hit == 0 ? 1 : 0.6), rnd.NextDouble() - 0.5);
    }

    public static void Kick(Bus bus, double t, double gain) => Voice(bus, t, 0.42, 0, 0.001, 0.05, x =>
    {
        var phase = 2 * Math.PI * (48 * x + 105 * 0.034 * (1 - Math.Exp(-x / 0.034)));
        return gain * (Math.Sin(phase) * Math.Exp(-x / 0.13) + 0.3 * Math.Sin(2 * phase) * Math.Exp(-x / 0.05)
                       + 0.18 * Math.Sin(2 * Math.PI * 1900 * x) * Math.Exp(-x / 0.004));
    });

    public static void Clap(Bus bus, double t, double gain, int seed)
    {
        foreach (var side in new[] { -0.55, 0.55 })
        {
            var rnd = new Random(8000 + seed * 2 + (side > 0 ? 1 : 0));
            var band = Biquad.BandPass(1650, 0.8);
            Voice(bus, t, 0.3, side, 0.0008, 0.04, x =>
            {
                double env = 0;
                for (int k = 0; k < 3; k++)
                    if (x >= k * 0.0105) env += Math.Exp(-(x - k * 0.0105) / 0.0055);
                if (x >= 0.024) env += 0.75 * Math.Exp(-(x - 0.024) / 0.07);
                return gain * env * band.Process(rnd.NextDouble() * 2 - 1);
            });
        }
    }

    public static void Hat(Bus bus, double t, double gain, int seed)
    {
        var rnd = new Random(9000 + seed);
        var high = Biquad.HighPass(6500);
        var soft = Biquad.LowPass(11000);
        Voice(bus, t, 0.09, 0.2, 0.0008, 0.02, x => gain * soft.Process(high.Process(rnd.NextDouble() * 2 - 1)) * Math.Exp(-x / 0.02));
    }

    /// <summary>Bass with harmonics, so it stays audible on phone speakers.</summary>
    public static void Bass(Bus bus, double t, double length, int midi, double gain)
    {
        var w = 2 * Math.PI * Hz(midi);
        Voice(bus, t, length, 0, 0.005, 0.03, x =>
            gain * Math.Exp(-x / 0.55) * Math.Tanh(1.1 * (Math.Sin(w * x) + 0.45 * Math.Sin(2 * w * x) + 0.22 * Math.Sin(3 * w * x) + 0.35 * Math.Sin(0.5 * w * x))));
    }

    /// <summary>Soft FM electric piano.</summary>
    public static void Keys(Bus bus, double t, double length, int midi, double gain, double pan)
    {
        var w = 2 * Math.PI * Hz(midi);
        Voice(bus, t, length, pan, 0.002, 0.05, x =>
            gain * (Math.Sin(w * x + 1.5 * Math.Exp(-x / 0.22) * Math.Sin(w * x)) * Math.Exp(-x / 0.75)
                    + 0.10 * Math.Sin(w * x + 0.6 * Math.Exp(-x / 0.05) * Math.Sin(14 * w * x)) * Math.Exp(-x / 0.12)));
    }

    /// <summary>Warm, slightly detuned stereo pad.</summary>
    public static void Pad(Bus bus, double t, double length, int midi, double gain)
    {
        foreach (var side in new[] { -0.6, 0.6 })
        {
            var w = 2 * Math.PI * Hz(midi) * (1 + side * 0.004);
            Voice(bus, t, length, side, 0.22, 0.3, x =>
            {
                double v = 0;
                for (int h = 1; h <= 5; h++) v += Math.Sin(h * w * x + h * side) / Math.Pow(h, 1.7);
                return gain * v;
            });
        }
    }

    /// <summary>Swept noise that peaks exactly at <paramref name="peak"/> (the scene cut).</summary>
    public static void Whoosh(Bus bus, double peak, double rise, double fall, double gain, int seed)
    {
        var rnd = new Random(5000 + seed);
        double ic1 = 0, ic2 = 0;
        int s0 = (int)Math.Round((peak - rise) * Rate), n = (int)((rise + fall) * Rate);
        for (int i = 0; i < n; i++)
        {
            var t = i / (double)Rate;
            var up = Math.Min(1, t / rise);
            var down = t <= rise ? 0 : (t - rise) / fall;
            var env = Math.Pow(up, 2.2) * Math.Pow(1 - down, 2.2);
            // state-variable band-pass, centre 300 Hz → 4 kHz → 1 kHz
            var g = Math.Tan(Math.PI * 300 * Math.Pow(13.3, up) * Math.Pow(0.25, down) / Rate);
            const double k = 1.1;
            var a1 = 1 / (1 + g * (g + k));
            var v3 = rnd.NextDouble() * 2 - 1 - ic2;
            var v1 = a1 * ic1 + g * a1 * v3;
            var v2 = ic2 + g * v1;
            ic1 = 2 * v1 - ic1;
            ic2 = 2 * v2 - ic2;
            var (gl, gr) = Pan(Math.Clamp(-0.6 + 1.2 * t / (rise + fall), -1, 1));
            bus.Add(s0 + i, gain * env * v1 * gl, gain * env * v1 * gr);
        }
    }

    /// <summary>Soft crash: high-passed noise with a long decay.</summary>
    public static void Crash(Bus bus, double t, double gain, double decay, int seed)
    {
        foreach (var side in new[] { -0.7, 0.7 })
        {
            var rnd = new Random(6000 + seed * 2 + (side > 0 ? 1 : 0));
            var high = Biquad.HighPass(3800);
            var soft = Biquad.LowPass(10000);
            Voice(bus, t, decay * 4, side, 0.002, 0.1, x => gain * soft.Process(high.Process(rnd.NextDouble() * 2 - 1)) * Math.Exp(-x / decay));
        }
    }

    /// <summary>Deep hit under the first and the last scene.</summary>
    public static void Impact(Bus bus, double t, double gain) => Voice(bus, t, 1.2, 0, 0.002, 0.2, x =>
    {
        var phase = 2 * Math.PI * (52 * x + 70 * 0.06 * (1 - Math.Exp(-x / 0.06)));
        return gain * (Math.Sin(phase) + 0.3 * Math.Sin(2 * phase)) * Math.Exp(-x / 0.3);
    });
}

/// <summary>Compact stereo room (Schroeder/Freeverb topology: parallel damped combs → series all-passes).</summary>
public static class Reverb
{
    private static readonly int[] Combs = { 1215, 1293, 1390, 1476, 1548, 1623, 1695, 1760 };
    private static readonly int[] AllPasses = { 605, 480, 371, 245 };

    public static Bus Process(Bus input, double feedback = 0.78, double damping = 0.35)
    {
        var output = new Bus(input.Length);
        Channel(input.L, output.L, 0, feedback, damping);
        Channel(input.R, output.R, 25, feedback, damping);
        return output;
    }

    private static void Channel(double[] x, double[] y, int spread, double feedback, double damping)
    {
        const int preDelay = 576; // 12 ms
        foreach (var size in Combs)
        {
            var line = new double[size + spread];
            double low = 0;
            for (int i = 0, p = 0; i < x.Length; i++)
            {
                var o = line[p];
                low = o * (1 - damping) + low * damping;
                line[p] = (i >= preDelay ? x[i - preDelay] : 0) + low * feedback;
                y[i] += o / Combs.Length;
                if (++p == line.Length) p = 0;
            }
        }
        foreach (var size in AllPasses)
        {
            var line = new double[size + spread];
            for (int i = 0, p = 0; i < y.Length; i++)
            {
                var o = line[p];
                line[p] = y[i] + o * 0.5;
                y[i] = o - y[i] * 0.5;
                if (++p == line.Length) p = 0;
            }
        }
    }
}
