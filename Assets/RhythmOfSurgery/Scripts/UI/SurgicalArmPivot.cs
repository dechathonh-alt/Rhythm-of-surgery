using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>
    /// The surgeon's arm. The shoulder never moves; the arm turns and the sleeve grows so the
    /// hand stays on the mouse.
    /// </summary>
    public sealed class SurgicalArmPivot : MonoBehaviour
    {
        /// <summary>Where the shoulder is, as a share of the screen. Below the bottom edge.</summary>
        public static readonly Vector2 ShoulderViewport = new Vector2(0.62f, -0.2f);
        /// <summary>The arm is a little see-through, so it never hides a circle.</summary>
        private const float ArmAlpha = 0.72f;
        private const float ArmScale = 1.5f;
        private const float MaxReach = 1900f;
        private const int OpenFrame = 24, GripFrame = 20;
        private const float GripSeconds = 0.08f;

        private RectTransform root, sleeve, hand, tool;
        private Image handImage, toolImage;
        private ArmFrame[] frames;
        private float grip;
        private int shown = -1;

        public Vector2 Shoulder => root.anchoredPosition;
        /// <summary>The hand's working point in screen pixels.</summary>
        public Vector2 TipOnScreen =>
            RectTransformUtility.WorldToScreenPoint(null, root.TransformPoint(Tip(hand.anchoredPosition.y)));

        public static SurgicalArmPivot Create(Transform parent, GameArtSO art)
        {
            var node = UiKit.Node(parent, Vector2.zero, Vector2.zero, "Arm");
            var arm = node.gameObject.AddComponent<SurgicalArmPivot>();
            arm.Build(art);
            return arm;
        }

        private void Build(GameArtSO art)
        {
            frames = art.armFrames;
            root = (RectTransform)transform;
            root.anchorMin = root.anchorMax = ShoulderViewport;
            root.anchoredPosition = Vector2.zero;

            var strip = UiKit.Box(root, Vector2.zero, Vector2.zero, Color.white, art.sleeve);
            sleeve = strip.rectTransform;
            sleeve.pivot = new Vector2(0.5f, 0f);
            if (art.sleeve != null) sleeve.sizeDelta = new Vector2(art.sleeve.rect.width * ArmScale, 0f);

            handImage = UiKit.Box(root, Vector2.zero, Vector2.zero, Color.white);
            hand = handImage.rectTransform;
            toolImage = UiKit.Box(root, Vector2.zero, new Vector2(110, 110), Color.white);
            toolImage.preserveAspect = true;
            toolImage.enabled = false;
            tool = toolImage.rectTransform;

            gameObject.AddComponent<CanvasGroup>().alpha = ArmAlpha;

            ShowFrame(OpenFrame);
        }

        private void ShowFrame(int index)
        {
            if (index == shown || index < 0 || index >= frames.Length) return;
            shown = index;
            var sprite = frames[index].sprite;
            handImage.sprite = sprite;
            hand.pivot = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
            hand.sizeDelta = sprite.rect.size * ArmScale;
        }

        private Vector2 Tip(float extension) => frames[shown].tip * ArmScale + new Vector2(0f, extension);

        public void HoldTool(Sprite icon)
        {
            if (toolImage.sprite == icon && toolImage.enabled == (icon != null)) return;
            toolImage.sprite = icon;
            toolImage.enabled = icon != null;
        }

        /// <summary>Puts the hand on a screen position. pressed closes it.</summary>
        public void Follow(Vector2 screenPosition, bool pressed)
        {
            grip = Mathf.MoveTowards(grip, pressed ? 1f : 0f, Time.deltaTime / GripSeconds);
            ShowFrame(Mathf.RoundToInt(Mathf.Lerp(OpenFrame, GripFrame, grip)));

            var parent = (RectTransform)root.parent;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPosition, null, out var point))
                return;
            var shoulder = (Vector2)root.localPosition;
            var reach = point - shoulder;

            var tip = frames[shown].tip * ArmScale;
            var distance = Mathf.Clamp(reach.magnitude, tip.magnitude, MaxReach);
            var extension = Mathf.Max(0f, Mathf.Sqrt(Mathf.Max(0f, distance * distance - tip.x * tip.x)) - tip.y);

            sleeve.sizeDelta = new Vector2(sleeve.sizeDelta.x, extension + 1f);
            hand.anchoredPosition = new Vector2(0f, extension);
            var end = tip + new Vector2(0f, extension);
            tool.anchoredPosition = end + new Vector2(0f, 18f);

            var turn = Mathf.Atan2(reach.y, reach.x) - Mathf.Atan2(end.y, end.x);
            root.localRotation = Quaternion.Euler(0, 0, turn * Mathf.Rad2Deg);
        }
    }
}
