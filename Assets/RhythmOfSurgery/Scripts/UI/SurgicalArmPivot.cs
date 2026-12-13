using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>
    /// The surgeon's arm. It reaches from a fixed shoulder on the side of the screen the mouse is
    /// on, turns and grows its sleeve so the hand stays on the mouse, and pinches on a click.
    /// </summary>
    public sealed class SurgicalArmPivot : MonoBehaviour
    {
        /// <summary>Where each shoulder is, as a share of the screen. Below the bottom edge.</summary>
        public static readonly Vector2 LeftShoulder = new Vector2(0.38f, -0.2f);
        public static readonly Vector2 RightShoulder = new Vector2(0.62f, -0.2f);
        public const float PinchSeconds = 0.12f;
        /// <summary>The mouse must go this far past the middle before the other arm comes in.</summary>
        private const float SideSlack = 0.04f;
        /// <summary>The arm is a little see-through, so it never hides a circle.</summary>
        private const float ArmAlpha = 0.72f;
        private const float ArmScale = 1.5f;
        private const float MaxReach = 1900f;

        private RectTransform root, sleeve, hand, tool;
        private Image handImage, toolImage;
        private ArmFrame[] frames;
        private float pinchLeft;
        private int column = 1, shown = -1;

        public Vector2 Shoulder => root.anchoredPosition;
        public bool UsingLeftArm => column == 0;
        public bool Pinching => pinchLeft > 0f;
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
            frames = art.surgeryHands;
            root = (RectTransform)transform;

            var strip = UiKit.Box(root, Vector2.zero, Vector2.zero, Color.white, art.sleeve);
            sleeve = strip.rectTransform;
            sleeve.pivot = new Vector2(0.5f, 0f);
            if (art.sleeve != null) sleeve.sizeDelta = new Vector2(art.sleeve.rect.width * ArmScale, 0f);

            handImage = UiKit.Box(root, Vector2.zero, Vector2.zero, Color.white);
            handImage.preserveAspect = true;
            hand = handImage.rectTransform;
            toolImage = UiKit.Box(root, Vector2.zero, new Vector2(110, 110), Color.white);
            toolImage.preserveAspect = true;
            toolImage.enabled = false;
            tool = toolImage.rectTransform;

            gameObject.AddComponent<CanvasGroup>().alpha = ArmAlpha;

            UseSide(1);
            ShowFrame(1);
        }

        /// <summary>0 is the left arm, 1 the right arm.</summary>
        private void UseSide(int side)
        {
            column = side;
            root.anchorMin = root.anchorMax = side == 0 ? LeftShoulder : RightShoulder;
            root.anchoredPosition = Vector2.zero;
            // The sleeve strip is shaded on one side, so it is turned over for the left arm.
            sleeve.localScale = new Vector3(side == 0 ? -1f : 1f, 1f, 1f);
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

        /// <summary>Puts the hand on a screen position. clicked closes it for a moment.</summary>
        public void Follow(Vector2 screenPosition, bool clicked)
        {
            pinchLeft = clicked ? PinchSeconds : Mathf.Max(0f, pinchLeft - Time.deltaTime);

            var across = screenPosition.x / Mathf.Max(1, Screen.width);
            if (column == 1 && across < 0.5f - SideSlack) UseSide(0);
            else if (column == 0 && across > 0.5f + SideSlack) UseSide(1);

            ShowFrame((Pinching ? 2 : 0) + column);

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
