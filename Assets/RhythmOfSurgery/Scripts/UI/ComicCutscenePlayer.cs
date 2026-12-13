using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>The intro comic. Each page adds its speech bubbles one at a time, then turns.</summary>
    public sealed class ComicCutscenePlayer : ScreenBase
    {
        /// <summary>The wait before each bubble, and after the last one.</summary>
        public const float BubbleSeconds = 2f;
        /// <summary>How long a page or a bubble takes to pop in.</summary>
        public const float PopSeconds = 0.18f;
        private const float PunchScale = 1.06f;
        private const float PopFrom = 0.85f;
        /// <summary>A slow frame does not skip past a bubble.</summary>
        private const float MaxStep = 0.1f;

        private readonly List<RectTransform> bubbles = new List<RectTransform>();
        private RectTransform stage, sheet;
        private int page, shown;
        private float pageTime;
        private bool left;

        public int Page => page;
        public int ShownBubbles => shown;
        public int BubbleCount => bubbles.Count;
        /// <summary>0 while the bubble is still hidden.</summary>
        public float BubbleScale(int i) => bubbles[i].gameObject.activeSelf ? bubbles[i].localScale.x : 0f;
        public float PageTime => pageTime;

        protected override void Build()
        {
            var backdrop = UiKit.Fill(transform, "Backdrop").gameObject.AddComponent<Image>();
            backdrop.color = Color.black;
            backdrop.raycastTarget = false;
            stage = ArtUi.Stage(transform);

            // Small and in the very corner, so it does not cover the words in a bubble there.
            var button = UiKit.Button(transform, "Skip  (Esc)", Vector2.zero, new Vector2(180, 54),
                UiKit.Cream, Leave);
            button.GetComponentInChildren<Text>().fontSize = 24;
            var skip = (RectTransform)button.transform;
            skip.anchorMin = skip.anchorMax = Vector2.one;
            skip.anchoredPosition = new Vector2(-98, -35);

            if (Art.comic != null && Art.comic.Length > 0) ShowPage(0);
        }

        private void ShowPage(int index)
        {
            if (sheet != null)
            {
                sheet.gameObject.SetActive(false);
                Destroy(sheet.gameObject);
            }
            page = index;
            shown = 0;
            pageTime = 0f;
            bubbles.Clear();

            // The stage scales itself to the screen, so the punch is on a node inside it.
            sheet = UiKit.Node(stage, Vector2.zero, new Vector2(1920, 1080), "Page");
            sheet.localScale = Vector3.one * PunchScale;
            var comic = Art.comic[index];
            ArtUi.Full(sheet, comic.page);
            foreach (var piece in comic.bubbles)
            {
                var bubble = ArtUi.Piece(sheet, piece).rectTransform;
                bubble.localScale = Vector3.one * PopFrom;
                bubble.gameObject.SetActive(false);
                bubbles.Add(bubble);
            }
        }

        private void Update()
        {
            if (left || stage == null) return;
            // No pictures: go straight on. Not done in Build, which runs while the screen is changing.
            if (sheet == null)
            {
                Leave();
                return;
            }

            pageTime += Mathf.Min(Time.deltaTime, MaxStep);
            sheet.localScale = Vector3.one * Pop(PunchScale, pageTime);

            for (var i = 0; i < bubbles.Count; i++)
            {
                var since = pageTime - (i + 1) * BubbleSeconds;
                if (since < 0f) break;
                if (i >= shown)
                {
                    bubbles[i].gameObject.SetActive(true);
                    shown = i + 1;
                    Sfx.Play(CueSynth.Clamp);
                }
                bubbles[i].localScale = Vector3.one * Pop(PopFrom, since);
            }

            if (pageTime < (bubbles.Count + 1) * BubbleSeconds) return;
            if (page + 1 < Art.comic.Length) ShowPage(page + 1);
            else Leave();
        }

        /// <summary>From a scale to full size, easing out, with no overshoot.</summary>
        private static float Pop(float from, float since) =>
            Mathf.Lerp(from, 1f, UiMotion.EaseOut(Mathf.Clamp01(since / PopSeconds)));

        private void Leave()
        {
            if (left) return;
            left = true;
            Flow.Go(GameState.CaseDrawer);
        }

        public override void Cancel() => Leave();
    }
}
