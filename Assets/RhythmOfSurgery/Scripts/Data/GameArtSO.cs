using System;
using UnityEngine;

namespace Potter
{
    /// <summary>A cut-out sprite and where it sits on its 1672x941 source picture (top-left origin).</summary>
    [Serializable]
    public struct ArtPiece
    {
        public Sprite sprite;
        public Rect area;
    }

    [Serializable]
    public struct ArmFrame
    {
        /// <summary>Its pivot is the bottom centre of the sleeve.</summary>
        public Sprite sprite;
        /// <summary>Sprite pixels from the pivot to the hand's working point, y up.</summary>
        public Vector2 tip;
    }

    /// <summary>Every picture the game uses. Built from Art/Source~ by the ArtBuilder menu.</summary>
    public sealed class GameArtSO : ScriptableObject
    {
        public const float SourceWidth = 1672f;
        public const float SourceHeight = 941f;

        [Header("Title")]
        [Tooltip("The title picture with the heart removed.")]
        public Sprite titleBackground;
        [Tooltip("The heart without the zip pull.")]
        public ArtPiece heart;
        public ArtPiece zipPull;
        [Tooltip("The part of the game name that overlaps the heart.")]
        public ArtPiece titleOverlay;

        [Header("Case drawer")]
        public Sprite drawerBackground;
        [Tooltip("0 green, 1 blue, 2 purple, 3 pink: back to front.")]
        public ArtPiece[] folders;
        public ArtPiece drawerFront;

        [Header("Folder in hand")]
        public Sprite tileBackground;
        [Tooltip("Same colour order, full 1672x941 pictures with the background removed.")]
        public Sprite[] hands;

        [Header("Surgery")]
        public Sprite surgeryBackground;
        public ArtPiece heartOrgan;
        public ArtPiece[] lungs;
        [Tooltip("30 frames, row by row from the top of the sheet.")]
        public ArmFrame[] armFrames;
        [Tooltip("A strip of sleeve, stretched from the shoulder up to the arm's pivot.")]
        public Sprite sleeve;

        public static GameArtSO Load() => Resources.Load<GameArtSO>("GameArt");
    }
}
