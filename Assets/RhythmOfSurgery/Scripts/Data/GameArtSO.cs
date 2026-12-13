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

    [Serializable]
    public struct PatientArt
    {
        public string caseId;
        public Sprite calm, pain;
    }

    /// <summary>One comic page of the intro.</summary>
    [Serializable]
    public struct ComicPage
    {
        [Tooltip("The page with its speech bubbles painted out.")]
        public Sprite page;
        [Tooltip("The bubbles, in reading order.")]
        public ArtPiece[] bubbles;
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

        [Tooltip("The white sign on the power button, drawn again over its light.")]
        public ArtPiece powerIcon;
        public ArtPiece gearIcon;
        public ArtPiece speakerIcon;

        [Header("Case drawer")]
        public Sprite drawerBackground;
        [Tooltip("Each folder lifted. 0 green, 1 blue, 2 purple, 3 pink: back to front.")]
        public ArtPiece[] folders;
        [Tooltip("The folders pushed down in front of each lifted one. Empty for the pink folder.")]
        public ArtPiece[] folderFronts;
        public ArtPiece drawerFront;

        [Header("Folder in hand")]
        public Sprite tileBackground;
        [Tooltip("Holds the patient's photo.")]
        public Sprite paperClip;
        [Tooltip("Same colour order, full 1672x941 pictures with the background removed.")]
        public Sprite[] hands;

        [Header("Surgery")]
        public Sprite surgeryBackground;
        public ArtPiece heartOrgan;
        public ArtPiece[] lungs;
        [Tooltip("2 x 2: row 0 open, row 1 pinch; column 0 left arm, column 1 right arm.")]
        public ArmFrame[] surgeryHands;
        [Tooltip("A strip of sleeve, stretched from the shoulder up to the arm's pivot.")]
        public Sprite sleeve;

        [Header("Intro cutscene")]
        public ComicPage[] comic;

        [Header("Patients")]
        public PatientArt[] patients;

        /// <summary>A patient's face, or null if the case has none.</summary>
        public Sprite Portrait(string caseId, bool pain)
        {
            foreach (var patient in patients)
                if (patient.caseId == caseId) return pain ? patient.pain : patient.calm;
            return null;
        }

        public static GameArtSO Load() => Resources.Load<GameArtSO>("GameArt");
    }
}
