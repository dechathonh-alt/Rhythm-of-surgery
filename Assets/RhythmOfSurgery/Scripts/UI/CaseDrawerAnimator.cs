using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>The open drawer. Point at a folder to lift it; click to take it out.</summary>
    public sealed class CaseDrawerAnimator : ScreenBase
    {
        public const float LiftPixels = 42f;
        public const float LiftSeconds = 0.18f;
        public const float OutlinePixels = 3f;
        /// <summary>Below this source row the drawer front covers the folders.</summary>
        private const float FrontTop = 702f;

        private static readonly Color32[] FolderColors =
        {
            new Color32(178, 224, 120, 255), new Color32(92, 200, 232, 255),
            new Color32(186, 116, 240, 255), new Color32(246, 98, 170, 255)
        };

        // The outline of each folder on the drawer picture, in source pixels, back to front.
        private static readonly Vector2[][] Shapes =
        {
            Shape(441,372, 462,350, 582,349, 596,323, 686,323, 700,349, 1215,349, 1233,372, 1233,480, 441,480),
            Shape(441,450, 462,428, 516,418, 525,414, 775,413, 788,384, 882,383, 896,413, 1227,428, 1236,560, 441,560),
            Shape(430,530, 445,508, 880,505, 893,470, 992,469, 1006,505, 1236,515, 1244,650, 430,650),
            Shape(424,620, 440,596, 598,596, 603,570, 638,575, 640,595, 972,594, 987,557, 1095,556, 1108,593, 1248,604, 1250,702, 424,702)
        };

        private readonly Image[] folders = new Image[4];
        private readonly Vector2[] rest = new Vector2[4];
        private readonly float[] lift = new float[4];
        private RectTransform stage, card;
        private Image strip;
        private Text song, patient, details;
        private Material outline;
        private int hovered = -1;

        public int Hovered => hovered;
        /// <summary>How far a folder is up, in canvas pixels.</summary>
        public float LiftOf(int i) => folders[i].rectTransform.anchoredPosition.y - rest[i].y;
        private int Count => Mathf.Min(folders.Length, Flow.Cases.Count);

        protected override void Build()
        {
            stage = ArtUi.Stage(transform);
            ArtUi.Full(stage, Art.drawerBackground);
            for (var i = 0; i < folders.Length; i++)
            {
                folders[i] = ArtUi.Piece(stage, Art.folders[i]);
                rest[i] = folders[i].rectTransform.anchoredPosition;
            }
            ArtUi.Piece(stage, Art.drawerFront);

            var shader = Resources.Load<Shader>("UIOutline");
            if (shader != null)
            {
                outline = new Material(shader);
                // The shader counts picture pixels; the picture is drawn a little larger than it is.
                outline.SetFloat("_Width", OutlinePixels / ArtUi.Scale);
            }

            BuildCard();
            UiKit.Button(transform, "Back  (Esc)", new Vector2(-790, 480), new Vector2(260, 70), UiKit.Cream, Cancel);
            var coins = UiKit.Title(transform, $"Coins {SaveStore.Read().coins}", 34, new Vector2(780, 480), new Vector2(300, 60));
            coins.color = UiKit.Gold;
            UiKit.Title(transform, "Pick a case file  (or press 1-4)", 34, new Vector2(0, -495), new Vector2(900, 50));
        }

        private void BuildCard()
        {
            var fill = UiKit.Card(stage, new Vector2(760, -40), new Vector2(370, 420), UiKit.Cream);
            card = (RectTransform)fill.transform.parent;
            strip = UiKit.Box(fill.transform, new Vector2(0, 170), new Vector2(330, 34), Color.white);
            song = UiKit.Label(fill.transform, "", 36, new Vector2(0, 85), new Vector2(340, 110));
            song.color = UiKit.Ink;
            patient = UiKit.Label(fill.transform, "", 30, new Vector2(0, -30), new Vector2(340, 80));
            patient.color = UiKit.Ink;
            details = UiKit.Label(fill.transform, "", 24, new Vector2(0, -130), new Vector2(340, 100));
            details.color = UiKit.Grape;
            card.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (stage == null) return;

            var point = ArtUi.ToSource(ArtUi.PointerIn(stage));
            var now = FolderAt(point);
            if (now != hovered)
            {
                hovered = now;
                if (hovered >= 0) Show(hovered);
            }

            for (var i = 0; i < folders.Length; i++)
            {
                lift[i] = Mathf.MoveTowards(lift[i], i == hovered ? 1f : 0f, Time.deltaTime / LiftSeconds);
                folders[i].rectTransform.anchoredPosition = rest[i] + Vector2.up * (LiftPixels * UiMotion.EaseOut(lift[i]));
                folders[i].material = i == hovered ? outline : null;
            }
            card.gameObject.SetActive(hovered >= 0);

            if (hovered >= 0 && UnifiedInputAdapter.ClickPressed) Select(hovered);
        }

        /// <summary>The front-most folder under a source point, or -1.</summary>
        private int FolderAt(Vector2 point)
        {
            if (point.y >= FrontTop) return -1;
            var raised = new Vector2(0, LiftPixels / ArtUi.Scale);
            for (var i = Count - 1; i >= 0; i--)
            {
                if (ArtUi.Inside(Shapes[i], point)) return i;
                // The lifted folder also counts where it is now, so it does not flicker.
                if (i == hovered && ArtUi.Inside(Shapes[i], point + raised)) return i;
            }
            return -1;
        }

        private void Show(int i)
        {
            var file = Flow.Cases[i];
            var tracks = TrackListSO.Load();
            var track = tracks.tracks[DifficultyRules.Index(file.difficulty)];
            var record = SaveStore.Read().records.Find(r => r.caseId == file.caseId);
            var state = record == null ? "new patient"
                : record.status == CaseStatus.Completed ? $"done  -  best {record.bestScore}%"
                : record.status == CaseStatus.PatientLost ? "patient lost last time" : "new patient";

            strip.color = FolderColors[i];
            song.text = $"{track.title}\n<size=30>{DifficultyRules.Name(file.difficulty).ToUpperInvariant()}</size>";
            patient.text = file.patientName;
            details.text = $"{file.condition}\n{state}";
        }

        public void Select(int index)
        {
            if (index < 0 || index >= Count) return;
            Flow.SelectedIndex = index;
            Sfx.Play(CueSynth.Clamp);
            Flow.Go(GameState.FolderInHand);
        }

        public override void Cancel() => Flow.Go(GameState.TitleHeart);

        public override void Number(int key) => Select(key - 1);

        private static Vector2[] Shape(params int[] values)
        {
            var points = new Vector2[values.Length / 2];
            for (var i = 0; i < points.Length; i++) points[i] = new Vector2(values[i * 2], values[i * 2 + 1]);
            return points;
        }

        private void OnDestroy()
        {
            if (outline != null) Destroy(outline);
        }
    }
}
