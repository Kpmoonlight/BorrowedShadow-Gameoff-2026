using UnityEngine;

namespace BorrowedShadow
{
    /// <summary>Put one in each scene: says which music belongs here. The persistent MusicPlayer does the rest.</summary>
    public class MusicCue : MonoBehaviour
    {
        public AudioClip[] clips = new AudioClip[0];
        [Tooltip("Loop the first clip forever (menu). Off = play the clips as a playlist (levels).")]
        public bool loopSingle;

        void Start()
        {
            if (clips == null || clips.Length == 0) return;
            if (loopSingle) MusicPlayer.Instance.PlayLoop(clips[0]);
            else MusicPlayer.Instance.PlayPlaylist(clips);
        }
    }
}
