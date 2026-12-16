using UnityEngine;

namespace M0.Game
{
    /// <summary>Looping score slots. One track per menu / stage, all synthesised at runtime.</summary>
    public enum MusicTrack
    {
        Menu = 0,
        LevelOne = 1,
        LevelTwo = 2,
        LevelThree = 3
    }

    /// <summary>
    /// 1937 Shanghai style placeholder score, generated into AudioClips at boot: swing eighths,
    /// harmonic minor changes, brushed snare, plucked upright bass and a muted lead. Four loops
    /// (menu + one per stage) share one small additive engine, so the project still ships with no
    /// audio files. Fades are unscaled, which keeps pause / results transitions alive while the
    /// fixed simulation step is frozen.
    /// </summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        const int SampleRate = 22050;
        const float LoopPeak = 0.55f;

        AudioSource source;
        readonly AudioClip[] clips = new AudioClip[4];
        MusicTrack current;
        bool hasTrack;

        float gain = 0.55f;
        float fade = 1f;
        float fadeTarget = 1f;
        float fadeSpeed = 1f;
        float duck = 1f;
        bool ducked;

        public bool IsPlaying
        {
            get { return source != null && source.isPlaying; }
        }

        public MusicTrack Current
        {
            get { return current; }
        }

        void Awake()
        {
            GameObject go = new GameObject("Music");
            go.transform.SetParent(transform, false);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.priority = 64;
        }

        /// <summary>Music bus gain, already multiplied by the master and music settings.</summary>
        public void SetGain(float value)
        {
            gain = Mathf.Clamp01(value);
        }

        public void Play(MusicTrack track, float fadeSeconds)
        {
            EnsureClip(track);
            if (clips[(int)track] == null)
            {
                return;
            }

            bool restart = !hasTrack || current != track || source.clip == null;
            current = track;
            hasTrack = true;
            if (restart)
            {
                source.Stop();
                source.clip = clips[(int)track];
                source.Play();
                fade = 0f;
            }

            FadeTo(1f, fadeSeconds);
        }

        public void FadeOut(float fadeSeconds)
        {
            FadeTo(0f, fadeSeconds);
        }

        /// <summary>Pause duck keeps the loop running silently, so resuming fades instead of restarting.</summary>
        public void SetDucked(bool value)
        {
            ducked = value;
        }

        void FadeTo(float target, float seconds)
        {
            fadeTarget = Mathf.Clamp01(target);
            fadeSpeed = 1f / Mathf.Max(0.02f, seconds);
        }

        void Update()
        {
            if (source == null)
            {
                return;
            }

            fade = Mathf.MoveTowards(fade, fadeTarget, fadeSpeed * Time.unscaledDeltaTime);
            duck = Mathf.MoveTowards(duck, ducked ? 0f : 1f, Time.unscaledDeltaTime / 0.30f);
            source.volume = gain * fade * duck;
        }

        void EnsureClip(MusicTrack track)
        {
            int index = (int)track;
            if (clips[index] == null)
            {
                clips[index] = Build(track);
            }
        }

        // ---- arrangement ----------------------------------------------------

        sealed class Song
        {
            public float Bpm;
            public int[] Chords;        // semitone roots over A, two bars each
            public bool[] Minor;        // chord quality per slot
            public int[] Phrase;        // scale degrees, 4 bars of eighths, -1 = rest
            public int Seed;
            public bool Ride;
            public float LeadGain;
            public float BassGain;
            public float ChordGain;
            public float BrushGain;
            public float Swing;
        }

        static readonly int[] Scale = { 0, 2, 3, 5, 7, 8, 11 }; // A harmonic minor

        static Song Spec(MusicTrack track)
        {
            switch (track)
            {
                case MusicTrack.LevelOne:
                    return new Song
                    {
                        Bpm = 96f,
                        Chords = new[] { 0, 8, 7, 0 },
                        Minor = new[] { true, true, false, true },
                        Phrase = new[]
                        {
                            0, 2, 3, -1, 4, -1, 3, 2,
                            4, -1, 5, -1, 4, 3, -1, -1,
                            5, 6, 5, 4, -1, 3, -1, 2,
                            0, -1, 1, -1, 0, -1, -1, -1
                        },
                        Seed = 23,
                        LeadGain = 0.15f,
                        BassGain = 0.17f,
                        ChordGain = 0.085f,
                        BrushGain = 0.05f,
                        Swing = 0.10f
                    };
                case MusicTrack.LevelTwo:
                    return new Song
                    {
                        Bpm = 104f,
                        Chords = new[] { 0, 3, 7, 0 },
                        Minor = new[] { true, true, false, true },
                        Phrase = new[]
                        {
                            2, 3, 4, -1, 4, 5, -1, 4,
                            3, -1, 2, 3, -1, 2, 0, -1,
                            4, 5, 6, -1, 5, 4, -1, 3,
                            2, -1, 0, -1, -1, -1, -1, -1
                        },
                        Seed = 37,
                        Ride = true,
                        LeadGain = 0.14f,
                        BassGain = 0.18f,
                        ChordGain = 0.09f,
                        BrushGain = 0.055f,
                        Swing = 0.11f
                    };
                case MusicTrack.LevelThree:
                    return new Song
                    {
                        Bpm = 84f,
                        Chords = new[] { 0, 1, 7, 0 },
                        Minor = new[] { true, false, false, true },
                        Phrase = new[]
                        {
                            0, -1, -1, 2, -1, -1, 1, -1,
                            2, -1, 3, -1, -1, -1, -1, -1,
                            4, -1, 3, -1, 2, -1, 1, -1,
                            0, -1, -1, -1, -1, -1, -1, -1
                        },
                        Seed = 53,
                        LeadGain = 0.13f,
                        BassGain = 0.19f,
                        ChordGain = 0.10f,
                        BrushGain = 0.04f,
                        Swing = 0.12f
                    };
                default:
                    return new Song
                    {
                        Bpm = 76f,
                        Chords = new[] { 0, 5, 7, 0 },
                        Minor = new[] { true, true, false, true },
                        Phrase = new[]
                        {
                            4, -1, 3, -1, 2, -1, -1, -1,
                            3, -1, 4, -1, 5, -1, -1, -1,
                            5, -1, 4, 3, 2, -1, -1, -1,
                            1, -1, 0, -1, -1, -1, -1, -1
                        },
                        Seed = 11,
                        LeadGain = 0.17f,
                        BassGain = 0.15f,
                        ChordGain = 0.08f,
                        BrushGain = 0.035f,
                        Swing = 0.13f
                    };
            }
        }

        static AudioClip Build(MusicTrack track)
        {
            Song song = Spec(track);
            float beat = 60f / song.Bpm;
            float eighth = beat * 0.5f;
            float bars = 8f;
            float seconds = bars * 4f * beat;
            float tail = 1.6f;

            int frames = Mathf.RoundToInt(seconds * SampleRate);
            int total = frames + Mathf.RoundToInt(tail * SampleRate);
            float[] buffer = new float[total];
            System.Random rng = new System.Random(song.Seed);

            int slots = Mathf.RoundToInt(bars * 8f);
            for (int slot = 0; slot < slots; slot++)
            {
                int bar = slot / 8;
                int chord = song.Chords[Mathf.Clamp(bar / 2, 0, song.Chords.Length - 1)];
                bool minor = song.Minor[Mathf.Clamp(bar / 2, 0, song.Minor.Length - 1)];
                float time = SlotTime(slot, beat, song.Swing);
                int frame = Mathf.RoundToInt(time * SampleRate);
                int inBar = slot % 8;

                // Bass: root on the downbeat, fifth on beat 3, chromatic approach on the and of 3.
                if (inBar == 0)
                {
                    AddPluck(buffer, frame, beat * 1.1f, Midi(45 + chord), song.BassGain, 3.4f);
                }
                else if (inBar == 4)
                {
                    AddPluck(buffer, frame, beat * 0.8f, Midi(52 + chord), song.BassGain * 0.85f, 4.2f);
                }
                else if (inBar == 6)
                {
                    int next = song.Chords[Mathf.Clamp((bar / 2 + 1) % song.Chords.Length, 0,
                        song.Chords.Length - 1)];
                    AddPluck(buffer, frame, beat * 0.45f, Midi(44 + next), song.BassGain * 0.6f, 6.5f);
                }

                // Comping stabs: and of 1, beat 2, and of 3.
                if (inBar == 2 || inBar == 3 || inBar == 6)
                {
                    int root = 57 + chord;
                    int third = minor ? 3 : 4;
                    AddTone(buffer, frame, 0.34f, Midi(root), song.ChordGain, 7f);
                    AddTone(buffer, frame + 3, 0.32f, Midi(root + third), song.ChordGain * 0.8f, 7.5f);
                    AddTone(buffer, frame + 5, 0.30f, Midi(root + 10), song.ChordGain * 0.7f, 8f);
                }

                // Brushed snare on 2 and 4, soft thump on 1 and 3, optional ride on every eighth.
                if (inBar == 2 || inBar == 6)
                {
                    AddBrush(buffer, frame, 0.26f, song.BrushGain, rng);
                }
                else if (inBar == 0 || inBar == 4)
                {
                    AddThump(buffer, frame, song.BrushGain * 1.2f, inBar == 0 ? 72f : 58f);
                }

                if (song.Ride)
                {
                    AddPing(buffer, frame, (slot % 2 == 0) ? 0.020f : 0.011f, 3900f + (slot % 3) * 260f);
                }

                int degree = song.Phrase[slot % song.Phrase.Length];
                if (slot >= 32 && slot < 48 && degree >= 0)
                {
                    degree = Mathf.Min(7, degree + 1);
                }

                if (slot >= 60)
                {
                    degree = slot == 60 ? 2 : (slot == 62 ? 0 : -1);
                }

                if (degree < 0)
                {
                    continue;
                }

                int nextSlot = (slot + 1) % song.Phrase.Length;
                bool gapAfter = song.Phrase[nextSlot] < 0;
                float hold = gapAfter ? eighth * 3.4f : eighth * 1.4f;
                AddLead(buffer, frame, hold, Midi(69 + Scale[Mathf.Clamp(degree, 0, Scale.Length - 1)]),
                    song.LeadGain);
            }

            // Fold the tail over the head so the clip loops without a seam.
            for (int i = 0; i < total - frames; i++)
            {
                buffer[i] += buffer[frames + i];
            }

            float peak = 0f;
            for (int i = 0; i < frames; i++)
            {
                float value = Mathf.Abs(buffer[i]);
                if (value > peak)
                {
                    peak = value;
                }
            }

            if (peak > 0.0001f)
            {
                float scale = LoopPeak / peak;
                if (scale < 1f)
                {
                    for (int i = 0; i < frames; i++)
                    {
                        buffer[i] *= scale;
                    }
                }
            }

            for (int i = 0; i < frames; i++)
            {
                buffer[i] = Mathf.Clamp(buffer[i], -1f, 1f);
            }

            float[] loop = new float[frames];
            System.Array.Copy(buffer, loop, frames);
            AudioClip clip = AudioClip.Create("bgm_" + track, frames, 1, SampleRate, false);
            clip.SetData(loop, 0);
            return clip;
        }

        static float SlotTime(int slot, float beat, float swing)
        {
            float beats = slot * 0.5f;
            if ((slot & 1) == 1)
            {
                beats += swing;
            }

            return beats * beat;
        }

        static float Midi(int note)
        {
            return 440f * Mathf.Pow(2f, (note - 69) / 12f);
        }

        static void AddLead(float[] buffer, int start, float seconds, float frequency, float gain)
        {
            int count = Mathf.Max(8, Mathf.RoundToInt(seconds * SampleRate));
            int attack = Mathf.Max(4, Mathf.RoundToInt(0.022f * SampleRate));
            int release = Mathf.Max(8, Mathf.RoundToInt(0.09f * SampleRate));
            for (int i = 0; i < count; i++)
            {
                int index = start + i;
                if (index >= buffer.Length)
                {
                    break;
                }

                float t = i / (float)SampleRate;
                float env = 1f;
                if (i < attack)
                {
                    env = i / (float)attack;
                }
                else if (i > count - release)
                {
                    env = Mathf.Clamp01((count - i) / (float)release);
                }

                env *= 0.72f + 0.28f * Mathf.Exp(-t * 1.8f);
                float vibrato = 1f + 0.004f * Mathf.Sin(t * Mathf.PI * 2f * 5.1f);
                float phase = Mathf.PI * 2f * frequency * vibrato * t;
                float value = Mathf.Sin(phase)
                              + 0.30f * Mathf.Sin(phase * 2f)
                              + 0.10f * Mathf.Sin(phase * 3f);
                buffer[index] += value * env * gain;
            }
        }

        static void AddPluck(float[] buffer, int start, float seconds, float frequency, float gain, float decay)
        {
            int count = Mathf.Max(8, Mathf.RoundToInt(seconds * SampleRate));
            int attack = Mathf.Max(2, Mathf.RoundToInt(0.008f * SampleRate));
            for (int i = 0; i < count; i++)
            {
                int index = start + i;
                if (index >= buffer.Length)
                {
                    break;
                }

                float t = i / (float)SampleRate;
                float env = Mathf.Min(1f, i / (float)attack) * Mathf.Exp(-t * decay);
                float phase = Mathf.PI * 2f * frequency * t;
                float value = Mathf.Sin(phase) + 0.34f * Mathf.Sin(phase * 2f) + 0.12f * Mathf.Sin(phase * 3f);
                buffer[index] += value * env * gain;
            }
        }

        static void AddTone(float[] buffer, int start, float seconds, float frequency, float gain,
            float decay)
        {
            int count = Mathf.Max(8, Mathf.RoundToInt(seconds * SampleRate));
            int attack = Mathf.Max(2, Mathf.RoundToInt(0.006f * SampleRate));
            for (int i = 0; i < count; i++)
            {
                int index = start + i;
                if (index >= buffer.Length)
                {
                    break;
                }

                float t = i / (float)SampleRate;
                float env = Mathf.Min(1f, i / (float)attack) * Mathf.Exp(-t * decay);
                float phase = Mathf.PI * 2f * frequency * t;
                float value = Mathf.Sin(phase) + 0.22f * Mathf.Sin(phase * 2f);
                buffer[index] += value * env * gain;
            }
        }

        static void AddBrush(float[] buffer, int start, float seconds, float gain, System.Random rng)
        {
            int count = Mathf.Max(8, Mathf.RoundToInt(seconds * SampleRate));
            float low = 0f;
            for (int i = 0; i < count; i++)
            {
                int index = start + i;
                if (index >= buffer.Length)
                {
                    break;
                }

                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                low = Mathf.Lerp(low, white, 0.55f);
                float env = Mathf.Exp(-t * 11f) * (1f - Mathf.Exp(-t * 220f));
                buffer[index] += low * env * gain;
            }
        }

        static void AddThump(float[] buffer, int start, float gain, float frequency)
        {
            int count = Mathf.RoundToInt(0.16f * SampleRate);
            for (int i = 0; i < count; i++)
            {
                int index = start + i;
                if (index >= buffer.Length)
                {
                    break;
                }

                float t = i / (float)SampleRate;
                float sweep = frequency * (1f + 0.6f * Mathf.Exp(-t * 60f));
                float env = Mathf.Exp(-t * 22f) * (1f - Mathf.Exp(-t * 400f));
                buffer[index] += Mathf.Sin(Mathf.PI * 2f * sweep * t) * env * gain;
            }
        }

        static void AddPing(float[] buffer, int start, float gain, float frequency)
        {
            int count = Mathf.RoundToInt(0.09f * SampleRate);
            for (int i = 0; i < count; i++)
            {
                int index = start + i;
                if (index >= buffer.Length)
                {
                    break;
                }

                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 55f) * (1f - Mathf.Exp(-t * 900f));
                buffer[index] += Mathf.Sin(Mathf.PI * 2f * frequency * t) * env * gain;
            }
        }
    }
}
