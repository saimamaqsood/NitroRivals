using System;
using System.IO;
using System.Media;
using System.Threading;
using System.Threading.Tasks;

namespace NitroRivals.Services;

public static class SoundService
{
    public static bool IsMuted { get; set; } = false;

    private static readonly string SoundsFolder =
        Path.Combine(AppContext.BaseDirectory, "Assets", "Sounds");

    private static bool _initialized = false;
    private static bool _bgmRunning = false;
    private static CancellationTokenSource? _bgmCts;

    public static void EnsureDefaultSounds(bool forceRegenerate = false)
    {
        if (_initialized && !forceRegenerate) return;
        _initialized = true;

        try
        {
            Directory.CreateDirectory(SoundsFolder);

            string nitroPath = Path.Combine(SoundsFolder, "nitro.wav");
            string hitPath = Path.Combine(SoundsFolder, "hit.wav");
            string finishPath = Path.Combine(SoundsFolder, "finish.wav");
            string bgmPath = Path.Combine(SoundsFolder, "bgm.wav");

            if (forceRegenerate || !File.Exists(nitroPath))
                WriteNitroWav(nitroPath);

            if (forceRegenerate || !File.Exists(hitPath))
                WriteHitWav(hitPath);

            if (forceRegenerate || !File.Exists(finishPath))
                WriteFanfareWav(finishPath);

            if (forceRegenerate || !File.Exists(bgmPath))
                WriteFastArcadeTrackWav(bgmPath);
        }
        catch
        {
            // Ignore audio setup errors so game loop never crashes
        }
    }

    public static void StartBackgroundMusic()
    {
        EnsureDefaultSounds(forceRegenerate: true);
        if (_bgmRunning) return;

        _bgmRunning = true;
        _bgmCts = new CancellationTokenSource();
        var token = _bgmCts.Token;

        string bgmPath = Path.Combine(SoundsFolder, "bgm.wav");

        Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    if (!IsMuted && File.Exists(bgmPath))
                    {
                        using var player = new SoundPlayer(bgmPath);
                        player.Load();
                        player.PlaySync();
                    }
                    else
                    {
                        await Task.Delay(300, token);
                    }
                }
                catch (TaskCanceledException)
                {
                    break;
                }
                catch
                {
                    try { await Task.Delay(500, token); } catch { break; }
                }
            }
            _bgmRunning = false;
        }, token);
    }

    public static void StopBackgroundMusic()
    {
        try
        {
            _bgmCts?.Cancel();
            _bgmRunning = false;
        }
        catch
        {
            // Ignore
        }
    }

    /// <summary>Bright two-note "ding" for picking up a coin.</summary>
    public static void PlayCoin()
    {
        try
        {
            Directory.CreateDirectory(SoundsFolder);
            string path = Path.Combine(SoundsFolder, "coin.wav");
            if (!File.Exists(path))
            {
                const int rate = 22050;
                int count = (int)(rate * 0.18);
                using var bw = new BinaryWriter(new FileStream(path, FileMode.Create, FileAccess.Write));
                WriteWavHeader(bw, rate, 1, 16, rate * 2, 2, count * 2);
                for (int i = 0; i < count; i++)
                {
                    double freq = i < count / 3 ? 988 : 1319;
                    double fade = 1.0 - (double)i / count;
                    bw.Write((short)(Math.Sin(2 * Math.PI * freq * i / rate) * fade * 12000));
                }
            }
            PlayEffectAsync("coin.wav");
        }
        catch
        {
            // sound problems must never stop the race
        }
    }

    public static void PlayNitro() => PlayEffectAsync("nitro.wav");
    public static void PlayHit() => PlayEffectAsync("hit.wav");
    public static void PlayFinish() => PlayEffectAsync("finish.wav");

    private static void PlayEffectAsync(string fileName)
    {
        if (IsMuted) return;

        EnsureDefaultSounds();
        string fullPath = Path.Combine(SoundsFolder, fileName);
        if (!File.Exists(fullPath)) return;

        Task.Run(() =>
        {
            try
            {
                using var player = new SoundPlayer(fullPath);
                player.Load();
                player.PlaySync();
            }
            catch
            {
                // Ignore playback errors
            }
        });
    }

    private static void WriteFastArcadeTrackWav(string path)
    {
        // Fast 32-step driving arcade progression (Dm -> Bb -> F -> C)
        const int sampleRate = 22050;
        const short bitsPerSample = 16;
        const short channels = 1;

        double stepDuration = 0.125; // Fast 125ms sixteenth/eighth feel
        int samplesPerStep = Math.Max(1, (int)(sampleRate * stepDuration));
        int steps = 32;
        int totalSamples = samplesPerStep * steps;

        int byteRate = sampleRate * channels * (bitsPerSample / 8);
        short blockAlign = (short)(channels * (bitsPerSample / 8));
        int dataSize = totalSamples * blockAlign;

        // Hooky racing melody line
        double[] melody =
        {
            587.33, 698.46, 880.00, 698.46, 587.33, 0.0,    880.00, 783.99,
            698.46, 587.33, 466.16, 587.33, 698.46, 880.00, 783.99, 698.46,
            659.25, 783.99, 987.77, 783.99, 659.25, 0.0,    987.77, 880.00,
            783.99, 659.25, 523.25, 659.25, 783.99, 698.46, 659.25, 587.33
        };

        // Pumping octave bassline
        double[] bass =
        {
            146.83, 293.66, 146.83, 293.66, 146.83, 293.66, 146.83, 293.66,
            116.54, 233.08, 116.54, 233.08, 116.54, 233.08, 116.54, 233.08,
            164.81, 329.63, 164.81, 329.63, 164.81, 329.63, 164.81, 329.63,
            130.81, 261.63, 130.81, 261.63, 130.81, 261.63, 196.00, 220.00
        };

        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);
        WriteWavHeader(bw, sampleRate, channels, bitsPerSample, byteRate, blockAlign, dataSize);

        var rng = new Random(777);
        double leadPhase = 0.0;
        double bassPhase = 0.0;

        for (int s = 0; s < steps; s++)
        {
            double leadFreq = melody[s];
            double bassFreq = bass[s];
            bool kick = (s % 4 == 0);
            bool snare = (s % 8 == 4);
            bool hat = (s % 2 == 1);

            for (int i = 0; i < samplesPerStep; i++)
            {
                double p = (double)i / samplesPerStep;
                double env = Math.Min(1.0, p * 16.0) * Math.Pow(1.0 - p, 0.55);

                double mix = 0.0;

                if (leadFreq > 0)
                {
                    leadPhase += (2.0 * Math.PI * leadFreq) / sampleRate;
                    double pulse = Math.Sin(leadPhase) >= 0 ? 0.7 : -0.7;
                    double warm = Math.Sin(leadPhase) * 0.5;
                    mix += (pulse * 0.11 + warm * 0.10) * env;
                }

                bassPhase += (2.0 * Math.PI * bassFreq) / sampleRate;
                double bWave = Math.Sin(bassPhase) + 0.3 * Math.Sin(2.0 * bassPhase);
                mix += bWave * 0.20 * (1.0 - 0.3 * p);

                if (kick && p < 0.4)
                {
                    double kp = p / 0.4;
                    double kFreq = 145.0 * Math.Exp(-4.8 * kp) + 45.0;
                    mix += Math.Sin(2.0 * Math.PI * kFreq * (i / (double)sampleRate)) * 0.25 * (1.0 - kp);
                }

                if (snare && p < 0.35)
                {
                    double sp = p / 0.35;
                    double noise = rng.NextDouble() * 2.0 - 1.0;
                    double body = Math.Sin(2.0 * Math.PI * 185.0 * (i / (double)sampleRate)) * 0.35;
                    mix += (noise * 0.55 + body) * 0.16 * (1.0 - sp);
                }

                if (hat && p < 0.2)
                {
                    double hp = p / 0.2;
                    mix += (rng.NextDouble() * 2.0 - 1.0) * 0.055 * (1.0 - hp);
                }

                short pcm = (short)Math.Clamp(mix * short.MaxValue, short.MinValue, short.MaxValue);
                bw.Write(pcm);
            }
        }
    }

    private static void WriteNitroWav(string path)
    {
        const int sampleRate = 22050;
        const short bitsPerSample = 16;
        const short channels = 1;
        int sampleCount = (int)(sampleRate * 0.35);
        int byteRate = sampleRate * channels * (bitsPerSample / 8);
        short blockAlign = (short)(channels * (bitsPerSample / 8));
        int dataSize = sampleCount * blockAlign;

        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);
        WriteWavHeader(bw, sampleRate, channels, bitsPerSample, byteRate, blockAlign, dataSize);

        var rng = new Random(101);
        double phase = 0.0;
        for (int i = 0; i < sampleCount; i++)
        {
            double t = (double)i / sampleCount;
            double freq = 240.0 + 820.0 * (t * t);
            phase += (2.0 * Math.PI * freq) / sampleRate;
            double env = Math.Sin(Math.PI * t);
            double sample = (Math.Sin(phase) * 0.35 + (rng.NextDouble() * 2.0 - 1.0) * 0.25) * env;
            short pcm = (short)Math.Clamp(sample * short.MaxValue, short.MinValue, short.MaxValue);
            bw.Write(pcm);
        }
    }

    private static void WriteHitWav(string path)
    {
        const int sampleRate = 22050;
        const short bitsPerSample = 16;
        const short channels = 1;
        int sampleCount = (int)(sampleRate * 0.24);
        int byteRate = sampleRate * channels * (bitsPerSample / 8);
        short blockAlign = (short)(channels * (bitsPerSample / 8));
        int dataSize = sampleCount * blockAlign;

        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);
        WriteWavHeader(bw, sampleRate, channels, bitsPerSample, byteRate, blockAlign, dataSize);

        var rng = new Random(202);
        for (int i = 0; i < sampleCount; i++)
        {
            double t = (double)i / sampleCount;
            double decay = Math.Exp(-6.0 * t);
            double thudFreq = 140.0 * Math.Exp(-3.5 * t) + 38.0;
            double thud = Math.Sin(2.0 * Math.PI * thudFreq * (i / (double)sampleRate));
            double crunch = rng.NextDouble() * 2.0 - 1.0;
            double sample = (thud * 0.55 + crunch * 0.45) * decay * 0.7;
            short pcm = (short)Math.Clamp(sample * short.MaxValue, short.MinValue, short.MaxValue);
            bw.Write(pcm);
        }
    }

    private static void WriteFanfareWav(string path)
    {
        double[] notes = { 587.33, 739.99, 880.00, 1174.66, 880.00, 1174.66 };
        const int sampleRate = 22050;
        const short bitsPerSample = 16;
        const short channels = 1;
        int samplesPerNote = (int)(sampleRate * 0.11);
        int totalSamples = samplesPerNote * notes.Length;
        int byteRate = sampleRate * channels * (bitsPerSample / 8);
        short blockAlign = (short)(channels * (bitsPerSample / 8));
        int dataSize = totalSamples * blockAlign;

        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);
        WriteWavHeader(bw, sampleRate, channels, bitsPerSample, byteRate, blockAlign, dataSize);

        double phase = 0.0;
        for (int n = 0; n < notes.Length; n++)
        {
            double freq = notes[n];
            for (int i = 0; i < samplesPerNote; i++)
            {
                double p = (double)i / samplesPerNote;
                phase += (2.0 * Math.PI * freq) / sampleRate;
                double env = Math.Min(1.0, p * 12.0) * (1.0 - p * 0.4);
                double sample = (Math.Sin(phase) * 0.25 + Math.Sin(2.0 * phase) * 0.12) * env;
                short pcm = (short)Math.Clamp(sample * short.MaxValue, short.MinValue, short.MaxValue);
                bw.Write(pcm);
            }
        }
    }

    private static void WriteWavHeader(
        BinaryWriter bw,
        int sampleRate,
        short channels,
        short bitsPerSample,
        int byteRate,
        short blockAlign,
        int dataSize)
    {
        bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataSize);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));

        bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((short)1);
        bw.Write(channels);
        bw.Write(sampleRate);
        bw.Write(byteRate);
        bw.Write(blockAlign);
        bw.Write(bitsPerSample);

        bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        bw.Write(dataSize);
    }
}