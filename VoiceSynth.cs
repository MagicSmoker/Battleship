using System;
using System.IO;
using System.Runtime.Versioning;
using System.Speech.Synthesis;
using System.Threading;

namespace Battleship;

/// Generates spoken lines via the OS's built-in text-to-speech (Windows SAPI) - no
/// bundled audio files. Two flavors: `Synthesize` runs the result through a
/// vocoder-style "computer voice" treatment for the sunk-ship line; `SynthesizeSpeech`
/// returns plain, natural TTS (with a chosen voice gender) for reading chat aloud.
/// Both gracefully return null wherever synthesis isn't available (e.g. non-Windows).
public static class VoiceSynth
{
    public class VoiceClip
    {
        public float[] Samples = Array.Empty<float>();
        public int SampleRate = 22050;
    }

    [SupportedOSPlatform("windows")]
    public static VoiceClip? Synthesize(string text)
    {
        var raw = SpeakToPcm(text, rate: 3, gender: null);
        if (raw == null) return null;
        return new VoiceClip { Samples = Vocode(raw.Samples, raw.SampleRate), SampleRate = raw.SampleRate };
    }

    /// Plain natural speech (no robot processing) in the requested voice gender,
    /// for reading an opponent's chat message aloud.
    [SupportedOSPlatform("windows")]
    public static VoiceClip? SynthesizeSpeech(string text, VoiceGender gender)
    {
        var raw = SpeakToPcm(text, rate: 0, gender: gender);
        if (raw == null) return null;

        // Just normalize loudness - no vocoder effect, this should sound like a
        // normal voice reading a message, not the sunk-ship "computer" line.
        float peak = 0f;
        foreach (var s in raw.Samples) peak = MathF.Max(peak, MathF.Abs(s));
        if (peak > 0.001f)
        {
            float gain = MathF.Min(0.95f / peak, 4f);
            for (int i = 0; i < raw.Samples.Length; i++) raw.Samples[i] *= gain;
        }
        return raw;
    }

    [SupportedOSPlatform("windows")]
    private static VoiceClip? SpeakToPcm(string text, int rate, VoiceGender? gender)
    {
        // SAPI's engine matching wants a proper STA thread - calling it from
        // whatever thread we're on (which raylib's audio backend may already have
        // pulled into MTA via WASAPI/COM) makes voice selection fail internally.
        VoiceClip? result = null;
        Exception? error = null;

        var thread = new Thread(() =>
        {
            try
            {
                using var synth = new SpeechSynthesizer();
                using var ms = new MemoryStream();
                if (gender != null)
                {
                    try { synth.SelectVoiceByHints(gender.Value); }
                    catch { /* keep the default voice */ }
                }
                synth.Rate = rate;
                synth.Volume = 100;
                synth.SetOutputToWaveStream(ms);
                synth.Speak(text);
                synth.SetOutputToNull();

                var (samples, sampleRate) = ParseWavPcmMono(ms.ToArray());
                if (samples.Length > 0)
                    result = new VoiceClip { Samples = samples, SampleRate = sampleRate };
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (error != null) Console.WriteLine($"[VoiceSynth] synthesis failed: {error}");
        return result;
    }

    private static (float[] samples, int sampleRate) ParseWavPcmMono(byte[] wav)
    {
        try
        {
            using var ms = new MemoryStream(wav);
            using var br = new BinaryReader(ms);

            if (new string(br.ReadChars(4)) != "RIFF") return (Array.Empty<float>(), 0);
            br.ReadInt32();
            if (new string(br.ReadChars(4)) != "WAVE") return (Array.Empty<float>(), 0);

            int channels = 1, sampleRate = 22050, bitsPerSample = 16;
            byte[]? data = null;

            while (ms.Position <= ms.Length - 8)
            {
                string chunkId = new string(br.ReadChars(4));
                int chunkSize = br.ReadInt32();
                long chunkStart = ms.Position;

                if (chunkId == "fmt ")
                {
                    br.ReadInt16();                 // audio format
                    channels = br.ReadInt16();
                    sampleRate = br.ReadInt32();
                    br.ReadInt32();                 // byte rate
                    br.ReadInt16();                 // block align
                    bitsPerSample = br.ReadInt16();
                }
                else if (chunkId == "data")
                {
                    data = br.ReadBytes(chunkSize);
                }

                long next = chunkStart + chunkSize + (chunkSize % 2);
                if (next <= ms.Position || next > ms.Length) break;
                ms.Position = next;
            }

            if (data == null || bitsPerSample != 16 || channels < 1) return (Array.Empty<float>(), 0);

            int sampleCount = data.Length / 2 / channels;
            var mono = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                int sum = 0;
                for (int c = 0; c < channels; c++)
                    sum += BitConverter.ToInt16(data, (i * channels + c) * 2);
                mono[i] = (sum / (float)channels) / 32768f;
            }
            return (mono, sampleRate);
        }
        catch
        {
            return (Array.Empty<float>(), 0);
        }
    }

    /// Classic "Dalek"-style robot voice: true ring modulation against a low-frequency
    /// carrier (multiplying by a bipolar sine, which folds in metallic sum/difference
    /// tones) mixed with the dry voice so words stay intelligible, plus light
    /// bit-crushing and a soft (not hard-clipping) limiter for digital grit.
    private static float[] Vocode(float[] samples, int sampleRate)
    {
        const float carrierHz = 42f;   // a bit sharper/more alarm-like than a mellow robot burr
        const int bitcrushLevels = 56; // subtle grit, not crunchy
        const float dryMix = 0.60f;
        const float wetMix = 0.40f;

        int n = samples.Length;
        var outw = new float[n];
        float phase = 0f;

        for (int i = 0; i < n; i++)
        {
            phase += carrierHz / sampleRate;
            if (phase >= 1f) phase -= 1f;
            float carrier = MathF.Sin(2f * MathF.PI * phase);

            float ringModded = samples[i] * carrier;
            float mixed = samples[i] * dryMix + ringModded * wetMix;

            float crushed = MathF.Round(mixed * bitcrushLevels) / bitcrushLevels;
            outw[i] = MathF.Tanh(crushed * 1.15f); // soft limiter, no hard clipping
        }

        // Normalize to a consistently loud, near-full-scale peak instead of
        // whatever level happened to fall out of the mix above.
        float peak = 0f;
        foreach (var s in outw) peak = MathF.Max(peak, MathF.Abs(s));
        if (peak > 0.001f)
        {
            float gain = 0.97f / peak;
            for (int i = 0; i < n; i++) outw[i] *= gain;
        }

        return outw;
    }
}
