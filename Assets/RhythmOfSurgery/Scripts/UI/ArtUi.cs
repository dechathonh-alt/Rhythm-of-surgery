using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>
    /// Places the cut-out art. "Source" points are pixels on the 1672 x 941 pictures, from the
    /// top left. "Stage" points are on the 1920 x 1080 canvas, from the centre.
    /// </summary>
    public static class ArtUi
    {
        public const float Scale = 1920f / GameArtSO.SourceWidth;

        public static RectTransform Stage(Transform parent)
        {
            var stage = UiKit.Node(parent, Vector2.zero, new Vector2(1920, 1080), "Stage");
            stage.gameObject.AddComponent<StageFit>();
            return stage;
        }

        public static Vector2 ToStage(float x, float y) =>
            new Vector2((x - GameArtSO.SourceWidth * 0.5f) * Scale, (GameArtSO.SourceHeight * 0.5f - y) * Scale);

        public static Vector2 ToSource(Vector2 stage) =>
            new Vector2(stage.x / Scale + GameArtSO.SourceWidth * 0.5f, GameArtSO.SourceHeight * 0.5f - stage.y / Scale);

        public static Image Full(Transform stage, Sprite sprite) =>
            UiKit.Box(stage, Vector2.zero, new Vector2(1920, 1080), Color.white, sprite);

        /// <summary>A cut-out at its own place. Pass the parent's source centre for a child of another piece.</summary>
        public static Image Piece(Transform parent, ArtPiece piece, Vector2? parentCentre = null)
        {
            var centre = piece.area.center;
            var position = ToStage(centre.x, centre.y);
            if (parentCentre.HasValue) position -= ToStage(parentCentre.Value.x, parentCentre.Value.y);
            return UiKit.Box(parent, position, piece.area.size * Scale, Color.white, piece.sprite);
        }

        /// <summary>The pointer as a point inside a rect, measured from its pivot.</summary>
        public static Vector2 PointerIn(RectTransform rect)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rect, UnifiedInputAdapter.PointerPosition, null, out var local);
            return local;
        }

        public static bool Inside(Vector2[] polygon, Vector2 point)
        {
            var inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                var a = polygon[i];
                var b = polygon[j];
                if (a.y > point.y != b.y > point.y
                    && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }
    }
}
