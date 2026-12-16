using UnityEngine;

namespace M0.Game
{
    /// <summary>
    /// One mix bus for the whole build: a procedural score player and the 19-voice SFX pool are
    /// scaled by master x music and master x sfx. Settings are polled every frame, so moving a
    /// volume row is audible at once. Pause and the clear report fade the music instead of pausing
    /// the AudioListener, which would cut the fade and the tail of the last gunshot.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        public SfxPlayer Sfx { get; private set; }

        MusicPlayer music;
        float appliedMusic = -1f;
        float appliedSfx = -1f;
        bool paused;

        void Awake()
        {
            music = gameObject.AddComponent<MusicPlayer>();
            Sfx = gameObject.AddComponent<SfxPlayer>();
        }

        public void PlayMenu()
        {
            music.Play(MusicTrack.Menu, 1.0f);
        }

        public void PlayLevel(int level)
        {
            MusicTrack track = MusicTrack.LevelOne;
            if (level == 3)
            {
                track = MusicTrack.LevelThree;
            }
            else if (level == 2)
            {
                track = MusicTrack.LevelTwo;
            }

            music.Play(track, 0.8f);
        }

        public void FadeOutMusic(float seconds)
        {
            music.FadeOut(seconds);
        }

        /// <summary>Idempotent; GameRoot pushes the pause flag every frame.</summary>
        public void SetPaused(bool value)
        {
            paused = value;
            music.SetDucked(value);
        }

        public void StopSfx()
        {
            if (Sfx != null)
            {
                Sfx.StopAll();
            }
        }

        void Update()
        {
            if (music == null || Sfx == null)
            {
                return;
            }

            float master = GameSettings.Master;
            float musicGain = master * GameSettings.Music;
            float sfxGain = master * GameSettings.Sfx;

            if (!Mathf.Approximately(musicGain, appliedMusic))
            {
                appliedMusic = musicGain;
                music.SetGain(musicGain * 0.70f);
            }

            if (!Mathf.Approximately(sfxGain, appliedSfx))
            {
                appliedSfx = sfxGain;
                Sfx.SetBusVolume(sfxGain);
            }

            music.SetDucked(paused);
        }
    }
}
