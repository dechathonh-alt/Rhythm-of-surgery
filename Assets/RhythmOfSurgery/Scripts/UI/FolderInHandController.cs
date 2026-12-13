using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>
    /// The chosen folder held in two hands. Everything written on it, and both sticky-note
    /// buttons, sit inside one rect that lies on the folder, so it all tilts and shakes with it.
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
        // Places on the flat cover, from its middle.
        public static readonly Vector2 PhotoPlace = new Vector2(10, 145);
        public static readonly Vector2 PhotoSize = new Vector2(176, 234);
        private static readonly Vector2 DetailsPlace = new Vector2(10, -28);
        public const float NoteTilt = 2.5f;
        /// <summary>A note under the pointer rises this many pixels in this many seconds.</summary>
        public const float HoverPixels = 6f;
        public const float HoverSeconds = 0.12f;
        public static readonly Color32 PrepareColor = new Color32(0xF7, 0xE9, 0xA0, 255);
        public static readonly Color32 BackColor = new Color32(0xEA, 0xDB, 0xC8, 255);
        public static readonly Color32 NoteInk = new Color32(0x2B, 0x21, 0x18, 255);
        private static readonly Color32 NoteShadow = new Color32(0, 0, 0, 0x47);
        private static readonly Color32 Tape = new Color32(0xD9, 0xC3, 0x8E, 0xC8);
        public static readonly Color32 PaperColor = new Color32(0xF2, 0xE6, 0xC9, 255);
        public static readonly Color32 Line = new Color32(0x3A, 0x2E, 0x24, 255);
        public static readonly Color32 StampRed = new Color32(0xB2, 0x22, 0x22, 255);

        // The inside of the left cover as it is drawn, in source pixels: a sheet seen at a slant.
        private static readonly Vector2 CoverBottomLeft = new Vector2(225, 820), CoverBottomRight = new Vector2(683, 875);
        private static readonly Vector2 CoverTopRight = new Vector2(678, 165), CoverTopLeft = new Vector2(300, 40);
        /// <summary>The same cover laid flat. The photo and name are placed on this.</summary>
        private static readonly Vector2 CoverFlat = new Vector2(480, 840);

        /// <summary>The open folder on the hand picture, in source pixels.</summary>
        private static readonly Rect FolderArea = new Rect(225f, 35f, 1185f, 850f);
        /// <summary>A rectangle that lies wholly on the folder, clear of its slanted edges.</summary>
        private static readonly Rect PageArea = new Rect(300f, 180f, 996f, 638f);

        /// <summary>A sticky note: the part that takes clicks stays put, the paper on it rises.</summary>
        private struct Note
        {
            public RectTransform area, paper;
        }

        private readonly List<Note> notes = new List<Note>();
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
            notes.Clear();
            Sticky("Back  (Esc)", new Vector2(-430, -290), new Vector2(220, 92), NoteTilt, BackColor, Cancel);
            Sticky("Prepare Tools  (Enter)", new Vector2(246, -290), new Vector2(380, 94), -NoteTilt, PrepareColor,
                Confirm);
            Sfx.Play(CueSynth.Incision);
        }

        /// <summary>The patient's photo, clipped to the left cover, with the details written under it.</summary>
        private void BuildProfile()
        {
            var file = Flow.SelectedCase;

            // Everything on the left cover is laid out flat on this sheet, then pitched with it.
            var cover = UiKit.Node(folder, Vector2.zero, CoverFlat, "Cover");
            var sheet = PaperPitch.Perspective.To(OnFolder(CoverBottomLeft), OnFolder(CoverBottomRight),
                OnFolder(CoverTopRight), OnFolder(CoverTopLeft));

            // The photo and its clip tilt together.
            var photo = UiKit.Node(cover, PhotoPlace, PhotoSize, "Photo");
            photo.localRotation = Quaternion.Euler(0, 0, PhotoAngle);
            var shadow = UiKit.Box(photo, new Vector2(6, -7), photo.sizeDelta, new Color32(46, 24, 60, 90));
            shadow.raycastTarget = false;
            var face = UiKit.Box(photo, Vector2.zero, photo.sizeDelta, Color.white, Art.Portrait(file.caseId, false));
            face.preserveAspect = true;
            face.enabled = face.sprite != null;
            var clip = UiKit.Box(photo, new Vector2(-PhotoSize.x * 0.3f, PhotoSize.y * 0.42f), new Vector2(30, 80),
                Color.white, Art.paperClip);
            clip.preserveAspect = true;
            clip.rectTransform.localRotation = Quaternion.Euler(0, 0, 8f);

            // Written straight on the cover: no card and no frame.
            var details = UiKit.Node(cover, DetailsPlace, new Vector2(330, 196), "PatientProfile");
            Fit(details, file.patientName, 34, 34, 38, Line);
            Rule(details, 8);
            Fit(details, $"Age  {file.age}", 24, -16, 30, Line);
            Rule(details, -40);
            Fit(details, file.procedure, 27, -66, 36, Line);

            PaperPitch.LayOn(cover, cover, sheet);
        }

        /// <summary>A point of the hand picture, in the folder rect's own units.</summary>
        private static Vector2 OnFolder(Vector2 source) =>
            ArtUi.ToStage(source.x, source.y) - ArtUi.ToStage(PageArea.center.x, PageArea.center.y);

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

        /// <summary>A button that is a sticky note, held on with a strip of masking tape.</summary>
        private void Sticky(string words, Vector2 position, Vector2 size, float angle, Color color,
            System.Action onClick)
        {
            UiKit.EnsureEventSystem();
            var area = UiKit.Node(folder, position, size, words);
            area.localRotation = Quaternion.Euler(0, 0, angle);
            var hit = area.gameObject.AddComponent<Image>();
            hit.color = Color.clear;

            var paper = UiKit.Node(area, Vector2.zero, size, "Note");
            UiKit.Box(paper, new Vector2(2, -2), size, NoteShadow);
            var face = UiKit.Box(paper, Vector2.zero, size, color);
            UiKit.Box(paper, new Vector2(0, size.y * 0.5f), new Vector2(size.x * 0.36f, 20), Tape)
                .rectTransform.localRotation = Quaternion.Euler(0, 0, -angle * 1.6f);

            var label = UiKit.Label(paper, words, 30, new Vector2(0, -6), size - new Vector2(28, 36));
            label.color = NoteInk;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = 30;

            var button = area.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                // Without this, Enter would press the last clicked button again.
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                onClick();
            });
            notes.Add(new Note { area = area, paper = paper });
        }

        /// <summary>The note under the pointer rises; the others settle back.</summary>
        private void Hover()
        {
            var pointer = UnifiedInputAdapter.PointerPosition;
            var lift = HoverPixels / HandScale;
            foreach (var note in notes)
            {
                var over = Arrived && RectTransformUtility.RectangleContainsScreenPoint(note.area, pointer, null);
                var y = Mathf.MoveTowards(note.paper.anchoredPosition.y, over ? lift : 0f,
                    lift * Time.deltaTime / HoverSeconds);
                note.paper.anchoredPosition = new Vector2(0, y);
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
            Hover();
        }

        public override void Cancel() => Flow.Go(GameState.CaseDrawer);

        public override void Confirm() => Flow.Go(GameState.ToolPrep);
    }
}
