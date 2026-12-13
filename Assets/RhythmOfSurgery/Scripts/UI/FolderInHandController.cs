using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>The chosen folder held in two hands, with the patient's page.</summary>
    public sealed class FolderInHandController : ScreenBase
    {
        public const float EntryPixels = 320f;
        public const float EntrySeconds = 0.25f;
        public const float MaxTilt = -4f;
        public const float WobblePixels = 12f;
        private const float WobbleSeconds = 0.35f;
        // Larger than the screen, so the cut ends of the arms stay hidden while it tilts.
        private const float HandScale = 1.12f;
        private const float RestY = -40f;

        /// <summary>The open folder on the hand picture, in source pixels.</summary>
        private static readonly Rect FolderArea = new Rect(225f, 35f, 1185f, 850f);
        private static readonly Vector2 PaperCentre = new Vector2(1012f, 475f);
        private const float PaperAngle = 5f;

        private RectTransform stage, hand;
        private float entry, tilt, tiltVelocity, wobbleLeft;

        public float Tilt => tilt;
        public Vector2 HandPosition => hand.anchoredPosition;
        public bool Arrived => entry >= 1f;

        protected override void Build()
        {
            stage = ArtUi.Stage(transform);
            ArtUi.Full(stage, Art.tileBackground);

            hand = UiKit.Node(stage, new Vector2(0, RestY - EntryPixels), new Vector2(1920, 1080), "Hand");
            var picture = ArtUi.Full(hand, Art.hands[Flow.SelectedIndex]);
            picture.rectTransform.localScale = Vector3.one * HandScale;
            WritePage();

            // In the top corners, so they do not cover the folder.
            UiKit.Button(transform, "Back  (Esc)", new Vector2(-822, 490), new Vector2(230, 72), UiKit.Cream, Cancel);
            UiKit.Button(transform, "Prepare Tools  (Enter)", new Vector2(724, 490), new Vector2(430, 72), UiKit.Mint, Confirm);
            Sfx.Play(CueSynth.Incision);
        }

        private void WritePage()
        {
            var file = Flow.SelectedCase;
            var track = TrackListSO.Load().tracks[DifficultyRules.Index(file.difficulty)];
            var record = SaveStore.Read().records.Find(r => r.caseId == file.caseId);
            var best = record != null && record.status == CaseStatus.Completed ? $"{record.bestScore}%" : "-";
            var window = Mathf.RoundToInt((float)(DifficultyRules.Window(file.difficulty) * 1000.0));

            var page = UiKit.Node(hand, ArtUi.ToStage(PaperCentre.x, PaperCentre.y) * HandScale,
                new Vector2(540, 700), "Page");
            page.localRotation = Quaternion.Euler(0, 0, PaperAngle);

            Line(page, "PATIENT FILE", 30, 290, UiKit.Grape);
            Line(page, file.patientName, 54, 215, UiKit.Ink);
            Line(page, file.condition, 30, 130, UiKit.Ink, 100);
            Line(page, $"Difficulty:  {DifficultyRules.Name(file.difficulty)}", 34, 20, UiKit.Ink);
            Line(page, $"Hit window:  {window} ms", 30, -35, UiKit.Ink);
            Line(page, $"Song:  {track.title}", 30, -100, UiKit.Ink);
            Line(page, $"Beat:  {track.bpm:0} bpm", 30, -150, UiKit.Ink);
            Line(page, $"Best accuracy:  {best}", 30, -215, UiKit.Ink);
            Line(page, "No questions. Cash only.", 24, -290, UiKit.Red);
        }

        private static void Line(Transform page, string text, int size, float y, Color color, float height = 60)
        {
            UiKit.Label(page, text, size, new Vector2(0, y), new Vector2(520, height)).color = color;
        }

        private void Update()
        {
            if (hand == null) return;

            // Where the pointer is on the picture, allowing for where the hand is now.
            var point = ArtUi.ToSource(ArtUi.PointerIn(hand) / HandScale);
            var over = Arrived && FolderArea.Contains(point);

            entry = Mathf.MoveTowards(entry, 1f, Time.deltaTime / EntrySeconds);
            var y = RestY - EntryPixels * (1f - UiMotion.EaseOut(entry));

            var target = over ? MaxTilt * Mathf.Clamp01((point.x - FolderArea.x) / FolderArea.width) : 0f;
            tilt = Mathf.Clamp(
                Mathf.SmoothDamp(tilt, target, ref tiltVelocity, 0.12f, Mathf.Infinity, Time.deltaTime), MaxTilt, 0f);

            if (over && UnifiedInputAdapter.ClickPressed)
            {
                wobbleLeft = WobbleSeconds;
                Sfx.Play(CueSynth.Clamp);
            }
            wobbleLeft = Mathf.Max(0f, wobbleLeft - Time.deltaTime);
            var fade = wobbleLeft / WobbleSeconds;
            // The first swing reaches the full 12 pixels, then it dies down.
            var x = WobblePixels * Mathf.Min(1f, fade * 1.2f) * Mathf.Sin((1f - fade) * Mathf.PI * 5f);

            hand.anchoredPosition = new Vector2(x, y);
            hand.localRotation = Quaternion.Euler(0, 0, tilt);
        }

        public override void Cancel() => Flow.Go(GameState.CaseDrawer);

        public override void Confirm() => Flow.Go(GameState.ToolPrep);
    }
}
