using System.Collections.Generic;
using UnityEngine;
using TrashTD.Audio;

namespace TrashTD.UI
{
    /// <summary>
    /// The act selection globe's sounds: the screen warming up, a tick as each mark of the tapes passes while the globe turns,
    /// the target locking on, the callout's letters, and the dive into an act (and back out). Each is a shared sound
    /// (<see cref="SfxId"/> UiGlobe..., files in SFX/UI) and plays its file when there is one; until then a sound made here in
    /// code stands in, so the screen is never silent. Played through <see cref="AudioManager"/>, so the SFX volume applies.
    /// </summary>
    public static class ActGlobeSounds
    {
        private const int SampleRate = 44100;
        private static readonly Dictionary<SfxId, AudioClip> Clips = new Dictionary<SfxId, AudioClip>();

        public static void Play(SfxId id, float volume = 1f, float pitch = 1f)
        {
            AudioManager audio = AudioManager.Instance;
            if (audio == null) return;
            if (!Clips.TryGetValue(id, out AudioClip clip) || clip == null)
            {
                clip = audio.GetClip(id);
                if (clip == null) clip = Make(id);
                Clips[id] = clip;
            }
            audio.PlaySfx(clip, volume, pitch);
        }

        // ─────────────────────────────────────────────────────
        //  The stand-in sounds
        // ─────────────────────────────────────────────────────

        private static AudioClip Make(SfxId id)
        {
            switch (id)
            {
                case SfxId.UiGlobeOpen: return Create("GlobeOpen", 0.7f, Open);
                case SfxId.UiGlobeTick: return Create("GlobeTick", 0.018f, Tick);
                case SfxId.UiGlobeLock: return Create("GlobeLock", 0.2f, Lock);
                case SfxId.UiGlobeType: return Create("GlobeType", 0.03f, Type);
                case SfxId.UiGlobeDive: return Create("GlobeDive", 0.8f, Dive);
                default: return null;
            }
        }

        private delegate float Wave(float t, float length, ref Noise noise);

        /// <summary>A cheap repeatable noise, and a low-pass filter over it.</summary>
        private struct Noise
        {
            private uint state;
            private float smooth;

            public float Next(float lowPass)
            {
                state = state * 1664525u + 1013904223u;
                float white = (state >> 8) / 8388608f - 1f;
                smooth += (white - smooth) * lowPass;
                return smooth;
            }

            public static Noise Seeded(uint seed) => new Noise { state = seed };
        }

        private static AudioClip Create(string name, float seconds, Wave wave)
        {
            int count = Mathf.RoundToInt(SampleRate * seconds);
            var data = new float[count];
            Noise noise = Noise.Seeded(12345u);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                // A few milliseconds of fade at both ends, so nothing clicks
                float edges = Mathf.Min(1f, Mathf.Min(t, seconds - t) / 0.003f);
                data[i] = Mathf.Clamp(wave(t, seconds, ref noise) * edges, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Sine(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);

        private static float Square(float hz, float t) => Mathf.Sign(Sine(hz, t));

        /// <summary>A soft thump, a whine rising as the tube warms and a hiss of static that dies away.</summary>
        private static float Open(float t, float length, ref Noise noise)
        {
            float thump = Sine(70f, t) * Mathf.Exp(-t * 14f) * 0.6f;
            float whine = Sine(300f + 2600f * t, t) * Mathf.Exp(-t * 2.5f) * Mathf.Min(1f, t / 0.12f) * 0.12f;
            float hiss = noise.Next(0.6f) * Mathf.Exp(-t * 5f) * 0.35f;
            return thump + whine + hiss;
        }

        /// <summary>A tiny dry click, like a dial's detent.</summary>
        private static float Tick(float t, float length, ref Noise noise)
        {
            return (Square(2100f, t) * 0.3f + noise.Next(0.9f) * 0.5f) * Mathf.Exp(-t * 320f);
        }

        /// <summary>Two rising beeps.</summary>
        private static float Lock(float t, float length, ref Noise noise)
        {
            float first = t < 0.07f ? Sine(988f, t) * 0.8f + Square(988f, t) * 0.12f : 0f;
            float second = t > 0.095f ? Sine(1480f, t) * 0.8f + Square(1480f, t) * 0.12f : 0f;
            float envelope = t < 0.07f ? Mathf.Exp(-t * 18f) : t > 0.095f ? Mathf.Exp(-(t - 0.095f) * 14f) : 0f;
            return (first + second) * envelope * 0.5f;
        }

        /// <summary>A short blip for each letter.</summary>
        private static float Type(float t, float length, ref Noise noise)
        {
            return (Sine(1700f, t) * 0.7f + Square(850f, t) * 0.12f) * Mathf.Exp(-t * 140f) * 0.45f;
        }

        /// <summary>Rushing air whose pitch falls as the globe rushes up, with a low hum under it.</summary>
        private static float Dive(float t, float length, ref Noise noise)
        {
            float k = t / length;
            float swell = Mathf.Sin(Mathf.PI * Mathf.Min(1f, k * 1.15f));
            float air = noise.Next(Mathf.Lerp(0.5f, 0.06f, k)) * 1.4f;
            float hum = Sine(Mathf.Lerp(220f, 70f, k), t) * 0.25f;
            return (air + hum) * swell * 0.55f;
        }
    }
}
