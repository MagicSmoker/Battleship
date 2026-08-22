using System;

namespace Battleship;

/// Procedurally synthesizes all sound effects as raw float sample buffers - no
/// audio asset files anywhere, same approach as gravwar-cs's SoundSynth.
public static class SoundSynth
{
    public const int SampleRate = 44100;
    private static readonly Random Rng = new();

    public static float[] Envelope(float[] wave, float attack = 0.01f, float release = 0.05f)
    {
        int n = wave.Length;
        var outWave = (float[])wave.Clone();
        int a = (int)(SampleRate * attack);
        int r = (int)(SampleRate * release);
        for (int i = 0; i < a && i < n; i++)
            outWave[i] *= (float)i / a;
        for (int i = 0; i < r && i < n; i++)
            outWave[n - 1 - i] *= (float)i / r;
        return outWave;
    }

    public static float[] Sine(float freq, float duration, float amp = 1f)
    {
        int n = (int)(SampleRate * duration);
        var w = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SampleRate;
            w[i] = MathF.Sin(2 * MathF.PI * freq * t) * amp;
        }
        return w;
    }

    public static float[] Sweep(float fStart, float fEnd, float duration, float amp = 0.5f, bool square = false)
    {
        int n = (int)(SampleRate * duration);
        var w = new float[n];
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            float frac = (float)i / n;
            float freq = fStart + (fEnd - fStart) * frac;
            phase += 2 * Math.PI * freq / SampleRate;
            float s = (float)Math.Sin(phase);
            w[i] = (square ? MathF.Sign(s) : s) * amp;
        }
        return w;
    }

    /// A sine that glides from fStart to fEnd on an exponential (musical) curve.
    public static float[] PitchDrop(float fStart, float fEnd, float duration, float amp = 1f)
    {
        int n = (int)(SampleRate * duration);
        var w = new float[n];
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            float frac = (float)i / n;
            float freq = fStart * MathF.Pow(fEnd / fStart, frac);
            phase += 2 * Math.PI * freq / SampleRate;
            w[i] = (float)Math.Sin(phase) * amp;
        }
        return w;
    }

    public static float[] ExpDecay(int n, float rate = 8f)
    {
        var w = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            w[i] = MathF.Exp(-rate * t);
        }
        return w;
    }

    public static float[] WhiteNoise(int n)
    {
        var w = new float[n];
        for (int i = 0; i < n; i++) w[i] = (float)(Rng.NextDouble() * 2 - 1);
        return w;
    }

    /// Random-walk noise - naturally bass-heavy/rumbly, unlike hissy white noise.
    public static float[] BrownNoise(int n)
    {
        var w = new float[n];
        float acc = 0f;
        for (int i = 0; i < n; i++)
        {
            acc += (float)(Rng.NextDouble() * 2 - 1);
            w[i] = acc;
        }
        float startV = w[0];
        float endV = w[n - 1];
        float peak = 0f;
        for (int i = 0; i < n; i++)
        {
            float drift = startV + (endV - startV) * ((float)i / (n - 1));
            w[i] -= drift;
            peak = MathF.Max(peak, MathF.Abs(w[i]));
        }
        if (peak > 1e-9f)
        {
            for (int i = 0; i < n; i++) w[i] /= peak;
        }
        return w;
    }

    /// Soft-clip toward analog-style saturation instead of harsh digital clipping.
    public static float[] Saturate(float[] wave, float drive = 1.6f)
    {
        var w = new float[wave.Length];
        float norm = MathF.Tanh(drive);
        for (int i = 0; i < wave.Length; i++)
            w[i] = MathF.Tanh(wave[i] * drive) / norm;
        return w;
    }

    public static float[] Mix(params float[][] parts)
    {
        int n = 0;
        foreach (var p in parts) n = Math.Max(n, p.Length);
        var w = new float[n];
        foreach (var p in parts)
            for (int i = 0; i < p.Length; i++) w[i] += p[i];
        return w;
    }

    public static float[] Concat(params float[][] parts)
    {
        int total = 0;
        foreach (var p in parts) total += p.Length;
        var outWave = new float[total];
        int offset = 0;
        foreach (var p in parts)
        {
            Array.Copy(p, 0, outWave, offset, p.Length);
            offset += p.Length;
        }
        return outWave;
    }

    // ------------------------------------------------------------- composites

    /// Layered blast: a sharp crack, a pitch-dropping sub-bass thump, and a
    /// rumbling noise body. `big` makes it deeper, longer, and adds a second
    /// delayed report plus scattered debris crackle, for a sunk ship.
    public static float[] Explosion(bool big, float duration)
    {
        int n = (int)(SampleRate * duration);

        int crackLen = (int)(SampleRate * (big ? 0.022f : 0.009f));
        var crack = new float[n];
        var crackEnv = ExpDecay(crackLen, big ? 30f : 40f);
        for (int i = 0; i < crackLen; i++)
            crack[i] = WhiteNoiseSample() * crackEnv[i] * (big ? 1.1f : 0.7f);

        float thumpStart = big ? 110f : 190f;
        float thumpEnd = big ? 22f : 45f;
        var thump = PitchDrop(thumpStart, thumpEnd, duration, 1f);
        var thumpDecay = ExpDecay(n, big ? 4.5f : 11f);
        for (int i = 0; i < n; i++) thump[i] *= thumpDecay[i];

        var rumble = BrownNoise(n);
        var rumbleDecay = ExpDecay(n, big ? 1.6f : 4f);
        for (int i = 0; i < n; i++) rumble[i] *= rumbleDecay[i];

        var mix = new float[n];
        for (int i = 0; i < n; i++)
            mix[i] = crack[i] * 0.8f + thump[i] * 0.95f + rumble[i] * (big ? 0.75f : 0.5f);

        if (big)
        {
            // A second, slightly softer report a beat later - the hull breaking up.
            int delay = (int)(SampleRate * 0.18f);
            int boomLen = Math.Min((int)(SampleRate * 0.5f), n - delay);
            if (boomLen > 0)
            {
                var boomThump = PitchDrop(90f, 26f, boomLen / (float)SampleRate, 0.8f);
                var boomDecay = ExpDecay(boomLen, 6f);
                var boomCrackEnv = ExpDecay(Math.Min(boomLen, (int)(SampleRate * 0.012f)), 35f);
                for (int i = 0; i < boomLen; i++)
                {
                    float v = boomThump[i] * boomDecay[i] * 0.75f;
                    if (i < boomCrackEnv.Length) v += WhiteNoiseSample() * boomCrackEnv[i] * 0.6f;
                    mix[delay + i] += v;
                }
            }

            // Scattered debris crackle trailing off after the main blast.
            int pops = 6;
            for (int p = 0; p < pops; p++)
            {
                int start = Math.Min(n - 300, (int)(n * (0.25f + p * 0.11f)));
                if (start < 0) continue;
                int length = Math.Min(180, n - start);
                var popEnv = ExpDecay(length, 28f);
                for (int i = 0; i < length; i++)
                    mix[start + i] += WhiteNoiseSample() * popEnv[i] * 0.35f;
            }
        }

        return Saturate(mix, big ? 1.9f : 1.4f);
    }

    private static float WhiteNoiseSample() => (float)(Rng.NextDouble() * 2 - 1);

    /// A watery plunk: a soft low "plop" under a quick broadband splash transient.
    public static float[] Splash(float duration = 0.35f)
    {
        int n = (int)(SampleRate * duration);

        var plop = PitchDrop(700f, 140f, duration * 0.5f, 0.6f);
        var plopEnv = ExpDecay(plop.Length, 10f);
        for (int i = 0; i < plop.Length; i++) plop[i] *= plopEnv[i];

        var spray = WhiteNoise(n);
        var sprayEnv = ExpDecay(n, 9f);
        for (int i = 0; i < n; i++) spray[i] *= sprayEnv[i] * 0.35f;

        var settle = BrownNoise(n);
        var settleEnv = ExpDecay(n, 5f);
        for (int i = 0; i < n; i++) settle[i] *= settleEnv[i] * 0.25f;

        return Mix(plop, spray, settle);
    }

    /// A short, dissonant two-tone buzz for an invalid action.
    public static float[] Buzz(float duration = 0.16f)
    {
        var a = Sweep(190, 170, duration, 0.35f, square: true);
        var b = Sweep(205, 185, duration, 0.3f, square: true);
        return Envelope(Mix(a, b), 0.002f, 0.03f);
    }

    /// A short mechanical clunk - a peg dropping into a hole.
    public static float[] Clunk(float duration = 0.10f)
    {
        int n = (int)(SampleRate * duration);
        var thump = PitchDrop(260, 70, duration, 0.8f);
        var thumpDecay = ExpDecay(n, 26f);
        for (int i = 0; i < n; i++) thump[i] *= thumpDecay[i];

        int crackLen = Math.Min(n, (int)(SampleRate * 0.006f));
        var crackEnv = ExpDecay(crackLen, 60f);
        var crack = new float[n];
        for (int i = 0; i < crackLen; i++) crack[i] = WhiteNoiseSample() * crackEnv[i] * 0.4f;

        return Mix(thump, crack);
    }

    /// A quick outgoing-shot whoosh: a soft crack followed by a falling tone.
    public static float[] Launch(float duration = 0.16f)
    {
        int n = (int)(SampleRate * duration);
        int crackLen = Math.Min(n, (int)(SampleRate * 0.01f));
        var crack = new float[n];
        var crackEnv = ExpDecay(crackLen, 35f);
        for (int i = 0; i < crackLen; i++) crack[i] = WhiteNoiseSample() * crackEnv[i] * 0.6f;

        var tone = PitchDrop(750, 220, duration, 0.7f);
        var toneDecay = ExpDecay(n, 12f);
        for (int i = 0; i < n; i++) tone[i] *= toneDecay[i];

        return Saturate(Mix(crack, tone), 1.3f);
    }

    /// A sharp hull-impact hit: a metallic crack/ring plus a tight punchy thump -
    /// snappier and brighter than the rumbling Explosion(), for a single-cell hit.
    public static float[] Impact(float duration = 0.3f)
    {
        int n = (int)(SampleRate * duration);

        int crackLen = Math.Min(n, (int)(SampleRate * 0.012f));
        var crack = new float[n];
        var crackEnv = ExpDecay(crackLen, 50f);
        for (int i = 0; i < crackLen; i++)
            crack[i] = WhiteNoiseSample() * crackEnv[i] * 0.8f;

        // Metallic ring: a couple of short high partials, like shrapnel off steel.
        var ring = Mix(
            Sine(1450, duration, 0.22f),
            Sine(2150, duration, 0.14f)
        );
        var ringEnv = ExpDecay(n, 22f);
        for (int i = 0; i < n; i++) ring[i] *= ringEnv[i];

        var thump = PitchDrop(240f, 60f, duration, 0.75f);
        var thumpDecay = ExpDecay(n, 16f);
        for (int i = 0; i < n; i++) thump[i] *= thumpDecay[i];

        var mix = new float[n];
        for (int i = 0; i < n; i++)
            mix[i] = crack[i] * 0.75f + ring[i] * 0.55f + thump[i] * 0.85f;

        return Saturate(mix, 1.3f);
    }

    public static float[] MenuBlip() => Envelope(Sine(600, 0.07f, 0.3f), 0.004f, 0.045f);

    public static float[] Victory()
    {
        return Concat(
            Envelope(Sine(523, 0.12f, 0.4f), 0.005f, 0.05f),
            Envelope(Sine(659, 0.12f, 0.4f), 0.005f, 0.05f),
            Envelope(Sine(784, 0.12f, 0.4f), 0.005f, 0.05f),
            Envelope(Sine(1047, 0.32f, 0.42f), 0.005f, 0.14f)
        );
    }

    public static float[] Defeat()
    {
        return Concat(
            Envelope(Sine(392, 0.16f, 0.35f), 0.005f, 0.06f),
            Envelope(Sine(349, 0.16f, 0.35f), 0.005f, 0.06f),
            Envelope(Sine(261, 0.45f, 0.35f), 0.005f, 0.2f)
        );
    }
}
