using System;
using System.Collections.Generic;
using System.IO;
using System.Speech.Synthesis;
using System.Threading;
using Raylib_cs;

namespace Battleship;

public class SoundBank
{
    public bool Enabled { get; private set; } = true;

    private Sound _menuSfx;
    private Sound _placeSfx;
    private Sound _invalidSfx;
    private Sound _launchSfx;
    private Sound _splashSfx;
    private Sound _hitSfx;
    private Sound _sunkSfx;
    private Sound _victorySfx;
    private Sound _defeatSfx;
    private Sound _sunkVoiceSfx;
    private bool _hasVoice;

    // Ad-hoc chat text-to-speech: synthesized on a background thread (SAPI is
    // slow enough to stutter a frame or two), drained and played on the main
    // thread via Update(). Sounds are tracked so finished ones can be unloaded -
    // chat volume over one session is unbounded, unlike the fixed startup SFX.
    private readonly object _speechLock = new();
    private readonly Queue<VoiceSynth.VoiceClip> _pendingSpeech = new();
    private readonly List<Sound> _liveSpeechSounds = new();

    public SoundBank()
    {
        // Synthesize the voice line before touching raylib's audio device - SAPI's
        // COM engine and WASAPI (which InitAudioDevice pulls in) don't share an
        // apartment cleanly, so this order avoids the conflict.
        VoiceSynth.VoiceClip? voiceClip = OperatingSystem.IsWindows()
            ? VoiceSynth.Synthesize("You sank my Battleship!")
            : null;

        try
        {
            if (!Raylib.IsAudioDeviceReady())
                Raylib.InitAudioDevice();
            if (!Raylib.IsAudioDeviceReady())
            {
                Enabled = false;
                return;
            }
        }
        catch
        {
            Enabled = false;
            return;
        }

        _menuSfx = ToSound(SoundSynth.MenuBlip());
        _placeSfx = ToSound(SoundSynth.Clunk());
        _invalidSfx = ToSound(SoundSynth.Buzz());
        _launchSfx = ToSound(SoundSynth.Launch());
        _splashSfx = ToSound(SoundSynth.Splash());
        _hitSfx = ToSound(SoundSynth.Impact());
        _sunkSfx = ToSound(SoundSynth.Explosion(big: true, duration: 1.4f));
        _victorySfx = ToSound(SoundSynth.Victory());
        _defeatSfx = ToSound(SoundSynth.Defeat());

        // Prefer the recorded voice line over the synthesized fallback, if it shipped
        // alongside the exe.
        string recordedPath = Path.Combine(AppContext.BaseDirectory, "Assets", "sunk_voice.wav");
        if (File.Exists(recordedPath))
        {
            var recorded = Raylib.LoadSound(recordedPath);
            if (Raylib.IsSoundValid(recorded))
            {
                _sunkVoiceSfx = recorded;
                _hasVoice = true;
            }
        }

        if (!_hasVoice && voiceClip != null)
        {
            _sunkVoiceSfx = ToSound(voiceClip.Samples, voiceClip.SampleRate);
            _hasVoice = true;
        }
    }

    private static unsafe Sound ToSound(float[] wave, int sampleRate = SoundSynth.SampleRate)
    {
        int n = wave.Length;
        short[] samples = new short[n];
        for (int i = 0; i < n; i++)
        {
            float v = Math.Clamp(wave[i], -1f, 1f);
            samples[i] = (short)(v * 32767);
        }

        fixed (short* ptr = samples)
        {
            Wave w = new Wave
            {
                SampleCount = (uint)n,
                SampleRate = (uint)sampleRate,
                SampleSize = 16,
                Channels = 1,
                Data = ptr,
            };
            return Raylib.LoadSoundFromWave(w);
        }
    }

    private void Play(Sound sound)
    {
        if (Enabled) Raylib.PlaySound(sound);
    }

    public void PlayMenu() => Play(_menuSfx);
    public void PlayPlace() => Play(_placeSfx);
    public void PlayInvalid() => Play(_invalidSfx);
    public void PlayLaunch() => Play(_launchSfx);
    public void PlaySplash() => Play(_splashSfx);
    public void PlayHit() => Play(_hitSfx);
    public void PlaySunk() => Play(_sunkSfx);
    public void PlayVictory() => Play(_victorySfx);
    public void PlayDefeat() => Play(_defeatSfx);
    public void PlaySunkVoice() { if (_hasVoice) Play(_sunkVoiceSfx); }

    /// Speaks arbitrary text (an opponent's chat message) aloud in the requested
    /// voice gender. Synthesis happens on a background thread; the resulting clip
    /// is picked up and played from the next Update() call on the main thread.
    public void SpeakText(string text, bool male)
    {
        if (!Enabled || string.IsNullOrWhiteSpace(text)) return;
        if (!OperatingSystem.IsWindows()) return;

        var gender = male ? VoiceGender.Male : VoiceGender.Female;
        var thread = new Thread(() =>
        {
            // Already confirmed OperatingSystem.IsWindows() above - the analyzer
            // just can't see a guard on the outer method through this closure.
#pragma warning disable CA1416
            var clip = VoiceSynth.SynthesizeSpeech(text, gender);
#pragma warning restore CA1416
            if (clip != null)
            {
                lock (_speechLock) { _pendingSpeech.Enqueue(clip); }
            }
        }) { IsBackground = true };
        thread.Start();
    }

    /// Call once per frame: plays any chat speech that finished synthesizing, and
    /// unloads speech sounds that have finished playing.
    public void Update()
    {
        if (!Enabled) return;

        List<VoiceSynth.VoiceClip>? ready = null;
        lock (_speechLock)
        {
            if (_pendingSpeech.Count > 0)
            {
                ready = new List<VoiceSynth.VoiceClip>(_pendingSpeech);
                _pendingSpeech.Clear();
            }
        }
        if (ready != null)
        {
            foreach (var clip in ready)
            {
                var sound = ToSound(clip.Samples, clip.SampleRate);
                Raylib.PlaySound(sound);
                _liveSpeechSounds.Add(sound);
            }
        }

        for (int i = _liveSpeechSounds.Count - 1; i >= 0; i--)
        {
            if (!Raylib.IsSoundPlaying(_liveSpeechSounds[i]))
            {
                Raylib.UnloadSound(_liveSpeechSounds[i]);
                _liveSpeechSounds.RemoveAt(i);
            }
        }
    }
}
