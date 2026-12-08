using System;
using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// Tiny procedural sound layer. The project intentionally ships no audio assets,
    /// so the BGM and every impact are synthesised at runtime.
    /// </summary>
    public static class RunnerAudio
    {
        private const int SampleRate = 44100;
        private const float TwoPi = Mathf.PI * 2f;

        private static AudioSource musicSource;
        private static AudioSource sfxSource;
        private static AudioClip music;
        private static AudioClip start;
        private static AudioClip jump;
        private static AudioClip flip;
        private static AudioClip ropeLanding;
        private static AudioClip blade;
        private static AudioClip pulse;
        private static AudioClip pickup;
        private static AudioClip hit;
        private static AudioClip warning;
        private static AudioClip sweep;
        private static AudioClip fail;
        private static AudioClip clear;
        private static AudioClip flight;
        private static readonly System.Random PitchRandom = new System.Random(7);
        private static bool ready;

        public static void Initialize()
        {
            if (ready || Application.isBatchMode)
                return;

            var host = new GameObject("Runner Audio");
            UnityEngine.Object.DontDestroyOnLoad(host);
            musicSource = host.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
            musicSource.volume = 0.16f;

            sfxSource = host.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
            sfxSource.volume = 0.65f;

            music = BuildMusic();
            start = BuildStart();
            jump = BuildJump();
            flip = BuildFlip();
            ropeLanding = BuildClip("Rope Landing", 0.12f, t =>
            {
                float envelope = Mathf.Exp(-t * 38f);
                return (Mathf.Sin(TwoPi * 260f * t) * 0.65f + Mathf.Sin(TwoPi * 780f * t) * 0.35f) * envelope;
            });
            blade = BuildBlade();
            pulse = BuildPulse();
            pickup = BuildPickup();
            hit = BuildHit();
            warning = BuildWarning();
            sweep = BuildSweep();
            fail = BuildFail();
            clear = BuildClear();
            flight = BuildFlight();

            ready = true;
            musicSource.clip = music;
            musicSource.Play();
        }

        public static void StartRun() => Play(start, 0.55f);
        public static void Jump() => Play(jump, 0.40f, 0.04f);
        public static void Flip() => Play(flip, 0.42f, 0.08f);
        public static void RopeLanded() => Play(ropeLanding, 0.42f);
        public static void Blade() => Play(blade, 0.55f, 0.05f);
        public static void Pulse() => Play(pulse, 0.75f, 0.03f);
        public static void Pickup() => Play(pickup, 0.45f, 0.06f);
        public static void Hit() => Play(hit, 0.55f, 0.06f);
        public static void Warning() => Play(warning, 0.42f, 0.02f);
        public static void Sweep() => Play(sweep, 0.50f, 0.05f);
        public static void Fail() => Play(fail, 0.65f, 0f);
        public static void Clear() => Play(clear, 0.85f, 0f);
        public static void Flight() => Play(flight, 0.60f, 0f);

        private static void Play(AudioClip clip, float volume, float pitchJitter = 0f)
        {
            if (!ready || clip == null || sfxSource == null)
                return;

            float jitter = pitchJitter == 0f
                ? 0f
                : (float)(PitchRandom.NextDouble() * 2.0 - 1.0) * pitchJitter;
            sfxSource.pitch = 1f + jitter;
            sfxSource.PlayOneShot(clip, volume);
        }

        private static AudioClip BuildStart()
        {
            return BuildClip("Start Sting", 0.30f, t =>
            {
                float e = 1f - t / 0.30f;
                float a = Mathf.Sin(TwoPi * 330f * t);
                float b = Mathf.Sin(TwoPi * 495f * t);
                float c = Mathf.Sin(TwoPi * 660f * t);
                return (a * 0.35f + b * 0.25f + c * 0.18f) * e;
            });
        }

        private static AudioClip BuildJump()
        {
            return BuildClip("Jump", 0.16f, t =>
            {
                float p = t / 0.16f;
                float f = Mathf.Lerp(260f, 760f, p);
                float e = 1f - p;
                return (Mathf.Sin(TwoPi * f * t) * 0.55f + Noise() * 0.06f) * e;
            });
        }

        private static AudioClip BuildFlip()
        {
            return BuildClip("Flip", 0.20f, t =>
            {
                float p = t / 0.20f;
                float f = Mathf.Lerp(180f, 980f, p * p);
                float e = Mathf.Sin(Mathf.PI * p);
                return (Mathf.Sin(TwoPi * f * t) * 0.20f + Noise() * 0.12f) * e;
            });
        }

        private static AudioClip BuildBlade()
        {
            return BuildClip("Blade", 0.28f, t =>
            {
                float e = Mathf.Exp(-t * 18f);
                float a = Mathf.Sin(TwoPi * 1320f * t);
                float b = Mathf.Sin(TwoPi * 1970f * t);
                float noise = Noise() * Mathf.Exp(-t * 55f);
                return (a * 0.30f + b * 0.18f + noise * 0.35f) * e;
            });
        }

        private static AudioClip BuildPulse()
        {
            return BuildClip("Pulse", 0.42f, t =>
            {
                float e = Mathf.Exp(-t * 9f);
                float f = Mathf.Lerp(90f, 36f, t / 0.42f);
                float body = Mathf.Sin(TwoPi * f * t) * 0.75f;
                return (body + Noise() * Mathf.Exp(-t * 30f) * 0.4f) * e;
            });
        }

        private static AudioClip BuildPickup()
        {
            return BuildClip("Pickup", 0.22f, t =>
            {
                float first = Mathf.Sin(TwoPi * 880f * t) * Mathf.Exp(-t * 22f);
                float second = Mathf.Sin(TwoPi * 1320f * t) * Mathf.Exp(-t * 18f) * 0.7f;
                return (first + second) * 0.45f;
            });
        }

        private static AudioClip BuildHit()
        {
            return BuildClip("Hit", 0.24f, t =>
            {
                float e = Mathf.Exp(-t * 20f);
                float thud = Mathf.Sin(TwoPi * 82f * t);
                return (thud * 0.55f + Noise() * 0.45f) * e;
            });
        }

        private static AudioClip BuildWarning()
        {
            return BuildClip("Warning", 0.18f, t =>
            {
                float pulse = Mathf.Repeat(t, 0.09f);
                float gate = pulse < 0.045f ? 1f : 0f;
                return Mathf.Sin(TwoPi * 640f * t) * gate * 0.35f;
            });
        }

        private static AudioClip BuildSweep()
        {
            return BuildClip("Sweep", 0.24f, t =>
            {
                float p = t / 0.24f;
                float e = Mathf.Sin(Mathf.PI * p);
                float f = Mathf.Lerp(1400f, 220f, p);
                return (Mathf.Sin(TwoPi * f * t) * 0.25f + Noise() * 0.28f) * e;
            });
        }

        private static AudioClip BuildFail()
        {
            return BuildClip("Fail", 0.62f, t =>
            {
                float p = t / 0.62f;
                float f = Mathf.Lerp(420f, 92f, p);
                float e = Mathf.Exp(-t * 4f);
                return (Mathf.Sin(TwoPi * f * t) * 0.55f + Mathf.Sin(TwoPi * f * 0.5f * t) * 0.25f) * e;
            });
        }

        private static AudioClip BuildClear()
        {
            return BuildClip("Clear", 0.85f, t =>
            {
                float e = Mathf.Exp(-t * 4.5f);
                float a = Mathf.Sin(TwoPi * 523.25f * t);
                float b = Mathf.Sin(TwoPi * 659.25f * t);
                float c = Mathf.Sin(TwoPi * 783.99f * t);
                return (a * 0.28f + b * 0.22f + c * 0.18f) * e;
            });
        }

        private static AudioClip BuildFlight()
        {
            return BuildClip("Flight", 0.75f, t =>
            {
                float p = t / 0.75f;
                float e = Mathf.Sin(Mathf.PI * p);
                float f = Mathf.Lerp(180f, 520f, p);
                return (Mathf.Sin(TwoPi * f * t) * 0.25f + Noise() * 0.10f) * e;
            });
        }

        /// <summary>
        /// Eight bars of a sparse A-minor taiko/shamisen loop at 120 BPM.
        /// It is deliberately quiet so it sits under the slash and impact sounds.
        /// </summary>
        private static AudioClip BuildMusic()
        {
            const float duration = 16f;
            const float beat = 0.5f;
            int samples = Mathf.RoundToInt(duration * SampleRate);
            var data = new float[samples];
            var random = new System.Random(11);
            int[] melody = { 0, 2, 4, 7, 4, 2, 0, 2, 7, 9, 7, 4, 2, 0, 2, 4 };
            float[] scale = { 220f, 246.94f, 261.63f, 293.66f, 329.63f, 349.23f, 392f, 440f, 493.88f, 523.25f };

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float beatT = t % beat;
                int beatIndex = Mathf.FloorToInt(t / beat);
                int bar = beatIndex / 4;
                float value = 0f;

                // Taiko-like kick.
                value += Mathf.Sin(TwoPi * (58f - 22f * beatT) * beatT) * Mathf.Exp(-beatT * 16f) * 0.34f;
                value += (float)(random.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-beatT * 90f) * 0.05f;

                // Low drone, one note per bar.
                float drone = 55f * (bar % 2 == 0 ? 1f : 1.1892f);
                value += Mathf.Sin(TwoPi * drone * t) * 0.10f;
                value += Mathf.Sin(TwoPi * drone * 2f * t) * 0.035f;

                // Plucked pentatonic line on eighth notes.
                int step = Mathf.FloorToInt(t / (beat * 0.5f));
                float noteT = t % (beat * 0.5f);
                float note = scale[melody[step % melody.Length] % scale.Length];
                float pluck = Mathf.Sin(TwoPi * note * t) + 0.35f * Mathf.Sin(TwoPi * note * 2f * t);
                value += pluck * Mathf.Exp(-noteT * 13f) * 0.055f;

                // Soft wind bed.
                value += ((float)random.NextDouble() * 2f - 1f) * 0.006f;
                data[i] = Mathf.Clamp(value, -0.9f, 0.9f);
            }

            FadeEdges(data, SampleRate / 50);
            var clip = AudioClip.Create("Rail Pulse", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildClip(string name, float seconds, Func<float, float> sample)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(seconds * SampleRate));
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
                data[i] = Mathf.Clamp(sample((float)i / SampleRate), -1f, 1f);
            FadeEdges(data, 64);
            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void FadeEdges(float[] data, int fadeSamples)
        {
            int fade = Mathf.Min(fadeSamples, data.Length / 2);
            for (int i = 0; i < fade; i++)
            {
                float k = (float)i / fade;
                data[i] *= k;
                data[data.Length - 1 - i] *= k;
            }
        }

        private static float Noise()
        {
            return (float)PitchRandom.NextDouble() * 2f - 1f;
        }
    }
}
