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
    }

    /// <summary>The songs, in the order Easy, Medium, Hard.</summary>
    public sealed class TrackListSO : ScriptableObject
    {
        public Track[] tracks;

        public static TrackListSO Load() => Resources.Load<TrackListSO>("TrackList");
    }
}
