using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>Greybox surgery screen: a note track, vital signs and messages. Built in code.</summary>
    public sealed class SurgeryView : MonoBehaviour
    {
        private const float HitLineX = -600f;
        private const float PixelsPerSecond = 420f;

        private static readonly string[] LaneLabels = { "←", "↓", "↑", "→", "J\nCUT", "K\nCLAMP" };
        private static readonly Color32[] LaneColors =
        {
            new Color32(56, 189, 248, 255), new Color32(45, 212, 191, 255),
            new Color32(167, 139, 250, 255), new Color32(251, 191, 36, 255),
            new Color32(239, 68, 68, 255), new Color32(148, 163, 184, 255)
        };

        private readonly List<RectTransform> notes = new List<RectTransform>();
        private Font font;
        private Text title, vitals, feedback, alert, progress;
        private RectTransform bloodFill;
        private GameObject panel;
        private Text panelText;

        public void Build(string heading, SurgeryChart chart)
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            title = Label(transform, heading, 40, new Vector2(0, 470), new Vector2(1800, 60));
            vitals = Label(transform, "", 36, new Vector2(0, 390), new Vector2(1800, 60));
            var bloodBack = Box(transform, new Vector2(0, 330), new Vector2(800, 30), new Color32(30, 41, 59, 255));
            bloodFill = Box(bloodBack, Vector2.zero, new Vector2(800, 30), new Color32(239, 68, 68, 255));
            bloodFill.anchorMin = bloodFill.anchorMax = bloodFill.pivot = new Vector2(0, 0.5f);
            alert = Label(transform, "", 44, new Vector2(0, 240), new Vector2(1800, 70));
            alert.color = new Color32(251, 191, 36, 255);

            var track = Box(transform, Vector2.zero, new Vector2(1920, 190), new Color32(15, 23, 42, 255));
            Box(track, new Vector2(HitLineX, 0), new Vector2(150, 190), new Color32(51, 65, 85, 255));
            Box(track, new Vector2(HitLineX, 0), new Vector2(8, 190), Color.white);

            foreach (var note in chart.Notes)
            {
                var box = Box(track, Vector2.zero, new Vector2(110, 130), LaneColors[(int)note.lane]);
                var label = Label(box, LaneLabels[(int)note.lane], 34, Vector2.zero, box.sizeDelta);
                label.color = new Color32(2, 6, 23, 255);
                box.gameObject.SetActive(false);
                notes.Add(box);
            }

            feedback = Label(transform, "", 60, new Vector2(0, -190), new Vector2(1800, 90));
            progress = Label(transform, "", 32, new Vector2(0, -300), new Vector2(1800, 60));
            Label(transform, "Arrows: stitch    J: cut    K: clamp    Esc: leave surgery", 28,
                new Vector2(0, -470), new Vector2(1800, 50));

            panel = Box(transform, Vector2.zero, new Vector2(1200, 520), new Color32(15, 23, 42, 250)).gameObject;
            panelText = Label(panel.transform, "", 44, Vector2.zero, new Vector2(1150, 500));
            panel.SetActive(false);
        }

        public void Refresh(SurgeryChart chart, SurgeryRun run, double songTime)
        {
            for (var i = 0; i < notes.Count; i++)
            {
                var x = HitLineX + (float)(chart.Notes[i].time - songTime) * PixelsPerSecond;
                var visible = i >= run.nextNote && x < 1100f;
                notes[i].gameObject.SetActive(visible);
                if (visible) notes[i].anchoredPosition = new Vector2(x, 0);
            }

            vitals.text = $"Heart {run.HeartRate:0} bpm      Blood {run.blood:0}%      Miss streak {run.missStreak}/{SurgeryRules.MissStreakLimit}";
            bloodFill.sizeDelta = new Vector2(8f * run.blood, 30);
            progress.text = $"Notes {run.nextNote}/{notes.Count}     Perfect {run.perfects}   Good {run.goods}   Miss {run.misses}";
            alert.text = run.organActive
                ? $"ORGAN FAILING!  Hit {SurgeryRules.OrganHitsNeeded - run.organHits} in a row  -  {Mathf.Max(0f, (float)(run.organDeadline - songTime)):0.0} s"
                : "";
        }

        public void ShowHit(HitResult hit)
        {
            var timing = double.IsNaN(hit.error) ? "" : $"  {hit.error * 1000:+0;-0;0} ms";
            feedback.text = hit.grade.ToString().ToUpperInvariant() + timing;
            feedback.color = hit.grade == HitGrade.Miss ? new Color32(239, 68, 68, 255)
                : hit.grade == HitGrade.Perfect ? new Color32(251, 191, 36, 255)
                : new Color32(56, 189, 248, 255);
        }

        public void ShowPanel(string message)
        {
            panelText.text = message;
            panel.SetActive(true);
        }

        private RectTransform Box(Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject("Box", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            go.GetComponent<Image>().color = color;
            return rect;
        }

        private Text Label(Transform parent, string text, int size, Vector2 position, Vector2 area)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = area;
            rect.anchoredPosition = position;
            var label = go.GetComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.text = text;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            return label;
        }
    }
}
