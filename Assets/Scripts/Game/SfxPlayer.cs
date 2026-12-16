using System.Collections.Generic;
using UnityEngine;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Procedural placeholder audio. Every clip is synthesised into an AudioClip at boot (noise
    /// bursts, sine sweeps and clicks), so the project still ships with zero audio assets.
    /// </summary>
    public sealed class SfxPlayer : MonoBehaviour
    {
        const int Voices = 12;
        const int SampleRate = 44100;

        readonly Dictionary<SfxId, AudioClip> clips = new Dictionary<SfxId, AudioClip>();
        AudioSource[] voices;
        int cursor;
        float bus = 1f;

        void Awake()
        {
            BuildClips();
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                GameObject go = new GameObject("Voice" + i);
                go.transform.SetParent(transform, false);
                AudioSource source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.volume = bus;
                voices[i] = source;
            }
        }

        /// <summary>Master x sfx gain from the settings page; ongoing one-shots follow it too.</summary>
        public void SetBusVolume(float value)
        {
            bus = Mathf.Clamp01(value);
            if (voices == null)
            {
                return;
            }

            for (int i = 0; i < voices.Length; i++)
            {
                if (voices[i] != null)
                {
                    voices[i].volume = bus;
                }
            }
        }

        public void StopAll()
        {
            if (voices == null)
            {
                return;
            }

            for (int i = 0; i < voices.Length; i++)
            {
                if (voices[i] != null)
                {
                    voices[i].Stop();
                }
            }
        }

        public void Play(SfxId id, float volume)
        {
            AudioClip clip;
            if (voices == null || !clips.TryGetValue(id, out clip))
            {
                return;
            }

            AudioSource source = voices[cursor];
            cursor = (cursor + 1) % voices.Length;
            source.Stop();
            source.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        void BuildClips()
        {
            clips[SfxId.Pistol] = Make("sfx_pistol", 0.14f, (t) =>
                Noise() * Env(t, 46f) * 0.55f + Mathf.Sin(Tau(150f * t)) * Env(t, 32f) * 0.35f);

            clips[SfxId.Thompson] = Make("sfx_thompson", 0.10f, (t) =>
                Noise() * Env(t, 60f) * 0.42f + Mathf.Sin(Tau(190f * t)) * Env(t, 40f) * 0.25f);

            clips[SfxId.Shotgun] = Make("sfx_shotgun", 0.30f, (t) =>
                Noise() * Env(t, 18f) * 0.72f + Mathf.Sin(Tau(82f * t)) * Env(t, 12f) * 0.45f);

            clips[SfxId.DryFire] = Make("sfx_dry", 0.05f, (t) =>
                Noise() * Env(t, 120f) * 0.35f + Mathf.Sin(Tau(2400f * t)) * Env(t, 90f) * 0.2f);

            clips[SfxId.Impact] = Make("sfx_impact", 0.07f, (t) =>
                Noise() * Env(t, 90f) * 0.3f + Mathf.Sin(Tau(900f * t)) * Env(t, 70f) * 0.25f);

            clips[SfxId.ImpactMetal] = Make("sfx_metal", 0.12f, (t) =>
                Mathf.Sin(Tau(1850f * t)) * Env(t, 55f) * 0.32f
                + Mathf.Sin(Tau(2600f * t)) * Env(t, 70f) * 0.18f
                + Noise() * Env(t, 80f) * 0.16f);

            clips[SfxId.ImpactStone] = Make("sfx_stone", 0.15f, (t) =>
                Noise() * Env(t, 38f) * 0.4f + Mathf.Sin(Tau(160f * t)) * Env(t, 30f) * 0.3f);

            clips[SfxId.Explosion] = Make("sfx_boom", 0.60f, (t) =>
                Noise() * Env(t, 6.5f) * 0.8f
                + Mathf.Sin(Tau(58f * t)) * Env(t, 4.2f) * 0.5f
                + Mathf.Sin(Tau(130f * t)) * Env(t, 9f) * 0.22f);

            clips[SfxId.Hurt] = Make("sfx_hurt", 0.22f, (t) =>
            {
                float f = Mathf.Lerp(240f, 110f, Mathf.Clamp01(t / 0.22f));
                return Mathf.Sin(Tau(f * t)) * Env(t, 13f) * 0.4f + Noise() * Env(t, 28f) * 0.14f;
            });

            clips[SfxId.PickupAmmo] = Make("sfx_ammo", 0.13f, (t) =>
            {
                float f = t < 0.05f ? 880f : 1320f;
                return Mathf.Sin(Tau(f * t)) * Env(t, 26f) * 0.3f;
            });

            clips[SfxId.PickupMolotov] = Make("sfx_molotov_pick", 0.15f, (t) =>
            {
                float f = t < 0.06f ? 660f : 990f;
                return Mathf.Sin(Tau(f * t)) * Env(t, 24f) * 0.3f;
            });

            clips[SfxId.Reload] = Make("sfx_reload", 0.16f, (t) =>
            {
                float click = (t < 0.03f || (t > 0.09f && t < 0.12f)) ? 1f : 0f;
                return (Noise() * 0.5f + Mathf.Sin(Tau(1300f * t)) * 0.3f) * click * Env(t, 20f);
            });

            clips[SfxId.MolotovThrow] = Make("sfx_whoosh", 0.20f, (t) =>
                Noise() * Env(t, 12f) * 0.22f);

            clips[SfxId.MolotovBreak] = Make("sfx_glass", 0.18f, (t) =>
                Noise() * Env(t, 30f) * 0.4f + Mathf.Sin(Tau(3100f * t)) * Env(t, 40f) * 0.15f);

            clips[SfxId.GateSlam] = Make("sfx_gate", 0.42f, (t) =>
                Mathf.Sin(Tau(62f * t)) * Env(t, 7f) * 0.55f
                + Noise() * Env(t, 9f) * 0.35f
                + Mathf.Sin(Tau(320f * t)) * Env(t, 24f) * 0.12f);

            clips[SfxId.GateOpen] = Make("sfx_gate_open", 0.55f, (t) =>
            {
                float f = Mathf.Lerp(120f, 420f, Mathf.Clamp01(t / 0.55f));
                return Mathf.Sin(Tau(f * t)) * 0.22f * (1f - Mathf.Clamp01(t / 0.55f))
                       + Noise() * 0.08f;
            });

            clips[SfxId.BossRoar] = Make("sfx_roar", 0.80f, (t) =>
            {
                float f = Mathf.Lerp(86f, 52f, Mathf.Clamp01(t / 0.8f));
                float saw = Mathf.Repeat(f * t, 1f) * 2f - 1f;
                return (saw * 0.35f + Noise() * 0.2f) * Env(t, 3.6f);
            });

            clips[SfxId.BossDown] = Make("sfx_boss_down", 1.10f, (t) =>
            {
                float f = Mathf.Lerp(70f, 34f, Mathf.Clamp01(t / 1.1f));
                return Mathf.Sin(Tau(f * t)) * Env(t, 2.6f) * 0.55f + Noise() * Env(t, 4f) * 0.28f;
            });

            clips[SfxId.EnemyDeath] = Make("sfx_death", 0.24f, (t) =>
                Noise() * Env(t, 22f) * 0.28f + Mathf.Sin(Tau(120f * t)) * Env(t, 18f) * 0.2f);
        }

        static float Tau(float phase)
        {
            return phase * Mathf.PI * 2f;
        }

        static float Env(float t, float decay)
        {
            return Mathf.Exp(-t * decay);
        }

        static float noiseState;

        static float Noise()
        {
            // Cheap deterministic-ish white noise; one shared oscillator is plenty for placeholders.
            noiseState = Mathf.Sin(noiseState * 12.9898f + 78.233f) * 43758.5453f;
            float value = noiseState - Mathf.Floor(noiseState);
            return value * 2f - 1f;
        }

        AudioClip Make(string name, float seconds, System.Func<float, float> generator)
        {
            int samples = Mathf.Max(8, Mathf.RoundToInt(seconds * SampleRate));
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                data[i] = Mathf.Clamp(generator(t), -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
