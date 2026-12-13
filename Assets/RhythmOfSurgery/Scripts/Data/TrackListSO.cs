using System;
using UnityEngine;

namespace Potter
{
    [Serializable]
    public struct Track
    {
        public string title;
        /// <summary>Easy, Medium or Hard.</summary>
        public string difficulty;
        public AudioClip clip;
        public double bpm;
        /// <summary>Seconds from the start of the clip to the first beat.</summary>
        public double firstBeat;
        /// <summary>How hard the song hits on each quarter beat from the first one, 0 to 1.</summary>
        public float[] accents;
    }

    /// <summary>One song for each level, 1 to 4, and the music of the menus.</summary>
    public sealed class TrackListSO : ScriptableObject
    {
        public Track[] tracks;
        public AudioClip menu;

        public static TrackListSO Load() => Resources.Load<TrackListSO>("TrackList");
    }
}
