using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>The numbers of the surgery screen effects.</summary>
    public static class SurgeryFx
    {
        public const float ShakeAmplitude = 0.35f;
        /// <summary>One unit of amplitude in pixels at 1920 x 1080.</summary>
        public const float ShakePixelsPerUnit = 100f;
        public const float ShakeSeconds = 0.18f;

        public static readonly Color32 BloodColor = new Color32(0x8A, 0x03, 0x03, 255);
        public const float BloodAlpha = 0.85f;
        public const float BloodFadeSeconds = 1.5f;
        /// <summary>The blood stays at full strength this long before it starts to fade.</summary>
        public const float BloodHoldSeconds = 0.3f;
    }

    /// <summary>
    /// Blood on the camera lens, on its own canvas above the game. It never takes clicks,
    /// and stays near the edges so the circles can still be seen.
    /// </summary>
    public sealed class CameraLens
    {
        private const int SortingOrder = 50;
        private const int Blobs = 14;

        private readonly CanvasGroup group;
        private readonly RectTransform root;
        private float age = float.MaxValue;

        public CameraLens()
        {
            var go = new GameObject("CameraLensCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            group = go.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            root = (RectTransform)go.transform;
        }

        public float Alpha => group != null ? group.alpha : 0f;

        public void Splat()
        {
            Clear();
            for (var i = 0; i < Blobs; i++) Blob(i);
            age = 0f;
            group.alpha = SurgeryFx.BloodAlpha;
        }

        public void Clear()
        {
            for (var i = root.childCount - 1; i >= 0; i--) Object.Destroy(root.GetChild(i).gameObject);
            age = float.MaxValue;
            group.alpha = 0f;
        }

        public void Destroy()
        {
            if (root != null) Object.Destroy(root.gameObject);
        }

        public void Tick(float seconds)
        {
            if (age >= SurgeryFx.BloodFadeSeconds) return;
            age += seconds;
            if (age >= SurgeryFx.BloodFadeSeconds)
            {
                Clear();
                return;
            }
            var fade = Mathf.InverseLerp(SurgeryFx.BloodHoldSeconds, SurgeryFx.BloodFadeSeconds, age);
            group.alpha = SurgeryFx.BloodAlpha * (1f - fade);
        }

        private void Blob(int index)
        {
            // Every other blob goes to the left or right edge, the rest to the top or bottom.
            var side = index % 4 < 2 ? -1f : 1f;
            var position = index % 2 == 0
                ? new Vector2(side * Random.Range(760f, 960f), Random.Range(-500f, 500f))
                : new Vector2(Random.Range(-900f, 900f), side * Random.Range(420f, 540f));
            var size = Random.Range(70f, 230f);
            UiKit.Box(root, position, new Vector2(size, size * Random.Range(0.7f, 1f)), SurgeryFx.BloodColor, UiKit.Circle);

            var drop = Random.insideUnitCircle.normalized * size * 0.75f;
            UiKit.Box(root, position + drop, Vector2.one * size * 0.2f, SurgeryFx.BloodColor, UiKit.Circle);

            if (index % 3 != 0) return;
            var run = Random.Range(80f, 200f);
            UiKit.Box(root, position + Vector2.down * (size * 0.3f + run * 0.5f), new Vector2(16, run), SurgeryFx.BloodColor);
        }
    }
}
