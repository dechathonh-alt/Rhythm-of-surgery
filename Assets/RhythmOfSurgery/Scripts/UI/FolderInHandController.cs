using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>
    /// The chosen folder held in two hands. Everything written on it, and both buttons, sit
    /// inside one rect that lies on the folder, so it all tilts and shakes with the folder.
    /// </summary>
    public sealed class FolderInHandController : ScreenBase
    {
        public const float EntryPixels = 320f;
        public const float EntrySeconds = 0.25f;
        public const float MaxTilt = -4f;
        public const float WobblePixels = 12f;
        public const float Padding = 16f;
        private const float WobbleSeconds = 0.35f;
        // Larger than the screen, so the cut ends of the arms stay hidden while it tilts.
        private const float HandScale = 1.12f;
        private const float RestY = -40f;
        private const float PaperAngle = 5f;
        public const float PhotoAngle = -2f;
        public static readonly Color32 PaperColor = new Color32(0xF2, 0xE6, 0xC9, 255);
        public static readonly Color32 Line = new Color32(0x3A, 0x2E, 0x24, 255);
        public static readonly Color32 StampRed = new Color32(0xB2, 0x22, 0x22, 255);
        private static readonly Color32 Manila = new Color32(0xE8, 0xCF, 0x98, 255);

        /// <summary>The open folder on the hand picture, in source pixels.</summary>
        private static readonly Rect FolderArea = new Rect(225f, 35f, 1185f, 850f);
        /// <summary>A rectangle that lies wholly on the folder, clear of its slanted edges.</summary>
        private static readonly Rect PageArea = new Rect(300f, 180f, 996f, 638f);

        private RectTransform stage, hand, folder;
        private float entry, tilt, tiltVelocity, wobbleLeft;

        public float Tilt => tilt;
        public Vector2 HandPosition => hand.anchoredPosition;
        public bool Arrived => entry >= 1f;
        /// <summary>Everything on the folder is inside this, at least Padding from its edges.</summary>
        public RectTransform FolderBounds => folder;

        protected override void Build()
        {
            stage = ArtUi.Stage(transform);
            ArtUi.Full(stage, Art.tileBackground);

            hand = UiKit.Node(stage, new Vector2(0, RestY - EntryPixels), new Vector2(1920, 1080), "Hand");
            var picture = ArtUi.Full(hand, Art.hands[Flow.SelectedIndex]);
            picture.rectTransform.localScale = Vector3.one * HandScale;

            var centre = PageArea.center;
            folder = UiKit.Node(hand, ArtUi.ToStage(centre.x, centre.y) * HandScale, PageArea.size * ArtUi.Scale,
                "Folder");
            folder.localScale = Vector3.one * HandScale;

            BuildProfile();
            BuildCaseNotes();
            Tab("Back  (Esc)", new Vector2(-430, -296), new Vector2(226, 82), Manila, Cancel);
            Tab("Prepare Tools  (Enter)", new Vector2(246, -292), new Vector2(400, 90), Manila, Confirm);
            Sfx.Play(CueSynth.Incision);
        }

        /// <summary>The patient's photo, clipped to the left cover, with the name under it.</summary>
        private void BuildProfile()
        {
            var file = Flow.SelectedCase;

            // The photo and its clip tilt together.
            var photo = UiKit.Node(folder, new Vector2(-355, 160), new Vector2(214, 284), "Photo");
            photo.localRotation = Quaternion.Euler(0, 0, PhotoAngle);
            var shadow = UiKit.Box(photo, new Vector2(6, -7), photo.sizeDelta, new Color32(46, 24, 60, 90));
            shadow.raycastTarget = false;
            var face = UiKit.Box(photo, Vector2.zero, photo.sizeDelta, Color.white, Art.Portrait(file.caseId, false));
            face.preserveAspect = true;
            face.enabled = face.sprite != null;
            var clip = UiKit.Box(photo, new Vector2(-64, 134), new Vector2(34, 92), Color.white, Art.paperClip);
            clip.preserveAspect = true;
            clip.rectTransform.localRotation = Quaternion.Euler(0, 0, 8f);

            var card = Paper(folder, new Vector2(-355, -86), new Vector2(330, 196));
            Fit(card, "PATIENT PROFILE", 20, 76, 26, StampRed);
            Rule(card, 60);
            Fit(card, file.patientName, 34, 34, 42, Line);
            Rule(card, 8);
            Fit(card, $"Age  {file.age}", 24, -16, 30, Line);
            Rule(card, -40);
            Fit(card, file.procedure, 27, -66, 36, Line);
            Rule(card, -90);
        }

        /// <summary>The rest of the case, typed on a ruled sheet over the folder's paper.</summary>
        private void BuildCaseNotes()
        {
            var file = Flow.SelectedCase;
            var track = TrackListSO.Load().tracks[DifficultyRules.Index(file.difficulty)];
            var record = SaveStore.Read().records.Find(r => r.caseId == file.caseId);
            var best = record != null && record.status == CaseStatus.Completed ? $"{record.bestScore}%" : "-";
            var window = Mathf.RoundToInt((float)(SurgeryRules.OkWindow * 1000.0));

            var page = Paper(folder, new Vector2(248, 4), new Vector2(520, 452));
            page.localRotation = Quaternion.Euler(0, 0, PaperAngle);

            Fit(page, "CASE NOTES", 30, 192, 40, Line);
            Rule(page, 166);
            Fit(page, file.condition, 34, 128, 66, Line);
            Rule(page, 92);
            Fit(page, $"Difficulty:  {DifficultyRules.Name(file.difficulty)}", 30, 62, 42, Line);
            Rule(page, 34);
            Fit(page, $"Hit window:  {window} ms", 28, 8, 38, Line);
            Rule(page, -18);
            Fit(page, $"Song:  {track.title}", 28, -44, 38, Line);
            Rule(page, -70);
            Fit(page, $"Beat:  {track.bpm:0} bpm", 28, -96, 38, Line);
            Rule(page, -122);
            Fit(page, $"Best accuracy:  {best}", 28, -148, 38, Line);
            Rule(page, -174);
            Fit(page, "No questions. Cash only.", 22, -200, 30, StampRed);

            Stamp(page, "UNLICENSED", new Vector2(178, 198), new Vector2(150, 40), 12f, 21);
        }

        /// <summary>A sheet of dossier paper with a thin ink edge.</summary>
        private static RectTransform Paper(Transform parent, Vector2 position, Vector2 size)
        {
            var edge = UiKit.Box(parent, position, size, Line);
            UiKit.Box(edge.transform, Vector2.zero, size - Vector2.one * 2f, PaperColor);
            // The edge is returned, so turning the sheet turns its edge with it.
            return edge.rectTransform;
        }

        /// <summary>A 1 px line across a sheet.</summary>
        private static void Rule(RectTransform sheet, float y) =>
            UiKit.Box(sheet, new Vector2(0, y), new Vector2(sheet.sizeDelta.x - 32f, 1f), Line);

        /// <summary>A rubber stamp: red words in a red frame, a little askew.</summary>
        private static void Stamp(Transform parent, string word, Vector2 position, Vector2 size, float angle, int font)
        {
            var frame = UiKit.Node(parent, position, size, "Stamp");
            frame.localRotation = Quaternion.Euler(0, 0, angle);
            var ink = (Color)StampRed;
            ink.a = 0.85f;
            UiKit.Box(frame, new Vector2(0, size.y * 0.5f), new Vector2(size.x, 4), ink);
            UiKit.Box(frame, new Vector2(0, -size.y * 0.5f), new Vector2(size.x, 4), ink);
            UiKit.Box(frame, new Vector2(size.x * 0.5f, 0), new Vector2(4, size.y + 4), ink);
            UiKit.Box(frame, new Vector2(-size.x * 0.5f, 0), new Vector2(4, size.y + 4), ink);
            UiKit.Label(frame, word, font, Vector2.zero, size).color = ink;
        }

        /// <summary>A button shaped like a folder tab, with a rubber-stamp frame round its words.</summary>
        private void Tab(string words, Vector2 position, Vector2 size, Color color, System.Action onClick)
        {
            var button = UiKit.Button(folder, words, position, size, color, () => onClick());
            var face = button.targetGraphic.transform;
            // The little raised tongue every file folder has.
            var tongue = UiKit.Card(button.transform, new Vector2(-size.x * 0.22f, size.y * 0.5f - 2f),
                new Vector2(size.x * 0.42f, 26), color);
            tongue.transform.parent.SetAsFirstSibling();

            var label = face.GetComponentInChildren<Text>();
            label.color = StampRed;
            label.fontSize = 30;
            label.rectTransform.sizeDelta = size - new Vector2(40, 30);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = 30;

            var inner = size - new Vector2(30, 28);
            var ink = (Color)StampRed;
            foreach (var side in new[] { -1f, 1f })
            {
                UiKit.Box(face, new Vector2(0, side * inner.y * 0.5f), new Vector2(inner.x, 3), ink);
                UiKit.Box(face, new Vector2(side * inner.x * 0.5f, 0), new Vector2(3, inner.y + 3), ink);
            }
        }

        /// <summary>A line that shrinks rather than spill out of its box.</summary>
        private static void Fit(Transform parent, string text, int size, float y, float height, Color color)
        {
            var width = ((RectTransform)parent).sizeDelta.x - 24f;
            var label = UiKit.Label(parent, text, size, new Vector2(0, y), new Vector2(width, height));
            label.color = color;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = size;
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
