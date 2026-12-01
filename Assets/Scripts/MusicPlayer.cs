using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>
    /// One music player for the whole game; it survives scene loads, so the level music keeps playing
    /// from room to room instead of restarting. Tracks change with a crossfade.
    /// Menu: one looping track. Levels: a playlist that moves on to the next track when one ends.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        const string VolumeKey = "BorrowedShadow.MusicVolume";

        static MusicPlayer instance;
        public static MusicPlayer Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("MusicPlayer");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<MusicPlayer>();
                }
                return instance;
            }
        }

        public static float Volume
        {
            get => PlayerPrefs.GetFloat(VolumeKey, 0.7f);
            set => PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value));
        }

        public float fadeTime = 1.6f;

        AudioSource[] sources;
        float[] fade;          // 0..1 per source
        float[] fadeTarget;
        int active = -1;
        AudioClip[] playlist = new AudioClip[0];
        int playlistIndex;
        bool loopSingle;

        public AudioClip CurrentClip => active >= 0 ? sources[active].clip : null;
        public float CurrentTime => active >= 0 ? sources[active].time : 0f;

        void Awake()
        {
            sources = new AudioSource[2];
            fade = new float[2];
            fadeTarget = new float[2];
            for (int i = 0; i < 2; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                s.priority = 0;
                s.volume = 0f;
                sources[i] = s;
            }
        }

        /// <summary>Loop one track (main menu). Does nothing if it is already the one playing.</summary>
        public void PlayLoop(AudioClip clip)
        {
            if (clip == null) return;
            loopSingle = true;
            playlist = new[] { clip };
            playlistIndex = 0;
            if (CurrentClip == clip) { sources[active].loop = true; return; }
            CrossfadeTo(clip, true);
        }

        /// <summary>Play a list of tracks one after another (levels). Keeps going if one of them is already playing.</summary>
        public void PlayPlaylist(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return;
            loopSingle = false;
            playlist = clips;
            int playing = System.Array.IndexOf(clips, CurrentClip);
            if (playing >= 0)
            {
                playlistIndex = playing;
                sources[active].loop = false;
                return;
            }
            playlistIndex = 0;
            CrossfadeTo(clips[0], false);
        }

        void CrossfadeTo(AudioClip clip, bool loop)
        {
            int next = active < 0 ? 0 : 1 - active;
            var s = sources[next];
            s.clip = clip;
            s.loop = loop;
            s.time = 0f;
            fade[next] = 0f;
            fadeTarget[next] = 1f;
            s.Play();
            if (active >= 0) fadeTarget[active] = 0f;
            active = next;
        }

        void Update()
        {
            float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime);
            float master = Volume;
            for (int i = 0; i < sources.Length; i++)
            {
                fade[i] = Mathf.MoveTowards(fade[i], fadeTarget[i], step);
                sources[i].volume = fade[i] * master;
                if (fade[i] <= 0f && fadeTarget[i] <= 0f && sources[i].isPlaying && i != active) sources[i].Stop();
            }

            // Playlist: start the next track a little before this one ends, so they overlap softly.
            if (!loopSingle && active >= 0 && playlist.Length > 0)
            {
                var s = sources[active];
                if (s.clip != null && s.clip.length > fadeTime * 2f && s.time >= s.clip.length - fadeTime)
                {
                    playlistIndex = (playlistIndex + 1) % playlist.Length;
                    CrossfadeTo(playlist[playlistIndex], false);
                }
            }
        }
    }
}
