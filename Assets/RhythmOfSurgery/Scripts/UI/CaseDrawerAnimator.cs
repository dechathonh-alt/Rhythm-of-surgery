using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>
    /// The open drawer. Point at a folder to lift it; click to take it out. The closed drawer is
    /// one picture. A lifted folder, and the folders pushed down in front of it, are laid over it.
    /// </summary>
    public sealed class CaseDrawerAnimator : ScreenBase
    {
        public const float LiftPixels = 42f;
        public const float LiftSeconds = 0.18f;
        public const float OutlinePixels = 3f;

        private static readonly Color32[] FolderColors =
        {
            new Color32(178, 224, 120, 255), new Color32(92, 200, 232, 255),
            new Color32(186, 116, 240, 255), new Color32(246, 98, 170, 255)
        };

        private sealed class Folder
        {
            public RectTransform state, slot, beforeSlot;
            public CanvasGroup group;
            public Image picture, before;
            public Vector2 home, beforeHome;
            /// <summary>How far up the folders in front start, so they slide down out of the way.</summary>
            public float drop;
            public float lift;
        }

        private readonly Folder[] folders = new Folder[4];
        private RectTransform stage, card;
        private Image strip;
        private Text song, patient, details;
        private Material outline;
        private int hovered = -1;

        public int Hovered => hovered;
        /// <summary>How far a folder has come up, in canvas pixels.</summary>
        public float LiftOf(int i) => LiftPixels * UiMotion.EaseOut(folders[i].lift);
        public Image FolderPicture(int i) => folders[i].picture;
        private int Count => Mathf.Min(folders.Length, Flow.Cases.Count);

        protected override void Build()
        {
            stage = ArtUi.Stage(transform);
            ArtUi.Full(stage, Art.drawerBackground);

            var shader = Resources.Load<Shader>("UIOutline");
            if (shader != null)
            {
                outline = new Material(shader);
                // The shader counts picture pixels; the picture is drawn a little larger than it is.
                outline.SetFloat("_Width", OutlinePixels / ArtUi.Scale);
            }

            var layers = UiKit.Node(stage, Vector2.zero, new Vector2(1920, 1080), "Folders");
            for (var i = 0; i < folders.Length; i++) folders[i] = MakeFolder(layers, i);
            ArtUi.Fitted(stage, Art.drawerFront, out _);

            BuildCard();
            UiKit.Button(transform, "Back  (Esc)", new Vector2(-790, 480), new Vector2(260, 70), UiKit.Cream, Cancel);
            var coins = UiKit.Title(transform, $"Coins {SaveStore.Read().coins}", 34, new Vector2(780, 480), new Vector2(300, 60));
            coins.color = UiKit.Gold;
            UiKit.Title(transform, "Pick a case file  (or press 1-4)", 34, new Vector2(0, -495), new Vector2(900, 50));
        }

        private Folder MakeFolder(Transform parent, int i)
        {
            var folder = new Folder { state = UiKit.Node(parent, Vector2.zero, new Vector2(1920, 1080), "Folder" + i) };
            folder.group = folder.state.gameObject.AddComponent<CanvasGroup>();
            folder.group.blocksRaycasts = false;

            folder.picture = ArtUi.Fitted(folder.state, Art.folders[i], out folder.slot);
            folder.home = folder.slot.anchoredPosition;

            if (i < DrawerShapes.Front.Length)
            {
                folder.before = ArtUi.Fitted(folder.state, Art.folderFronts[i], out folder.beforeSlot);
                folder.beforeHome = folder.beforeSlot.anchoredPosition;
                var closedTop = float.MaxValue;
                foreach (var point in DrawerShapes.Rest[i + 1]) closedTop = Mathf.Min(closedTop, point.y);
                folder.drop = (DrawerShapes.FrontTops[i][0] - closedTop) * ArtUi.Scale;
            }

            folder.state.gameObject.SetActive(false);
            return folder;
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
                if (hovered >= 0)
                {
                    Show(hovered);
                    folders[hovered].state.SetAsLastSibling();
                }
            }

            for (var i = 0; i < folders.Length; i++) Move(folders[i], i == hovered);
            card.gameObject.SetActive(hovered >= 0);

            if (hovered >= 0 && UnifiedInputAdapter.ClickPressed) Select(hovered);
        }

        /// <summary>Slides one folder towards up or down. Only positions and fading change.</summary>
        private void Move(Folder folder, bool up)
        {
            folder.lift = Mathf.MoveTowards(folder.lift, up ? 1f : 0f, Time.deltaTime / LiftSeconds);
            var shown = up || folder.lift > 0f;
            folder.state.gameObject.SetActive(shown);
            if (!shown) return;

            var eased = UiMotion.EaseOut(folder.lift);
            folder.group.alpha = Mathf.Clamp01(folder.lift * 3f);
            folder.slot.anchoredPosition = folder.home + Vector2.down * (LiftPixels * (1f - eased));
            if (folder.beforeSlot != null)
                folder.beforeSlot.anchoredPosition = folder.beforeHome + Vector2.up * (folder.drop * (1f - eased));
            folder.picture.material = up ? outline : null;
        }

        /// <summary>The folder under a source point, or -1.</summary>
        private int FolderAt(Vector2 point)
        {
            if (point.y >= DrawerShapes.FrontTop) return -1;

            // While one is up, go by where things are drawn now, so it does not flicker.
            if (hovered >= 0)
            {
                if (hovered < DrawerShapes.Front.Length && ArtUi.Inside(DrawerShapes.Front[hovered], point))
                {
                    var tops = DrawerShapes.FrontTops[hovered];
                    for (var k = tops.Length - 1; k >= 0; k--)
                        if (point.y >= tops[k] && hovered + 1 + k < Count) return hovered + 1 + k;
                    return hovered;
                }
                if (ArtUi.Inside(DrawerShapes.Raised[hovered], point)) return hovered;
            }

            for (var i = Count - 1; i >= 0; i--)
                if (ArtUi.Inside(DrawerShapes.Rest[i], point)) return i;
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

        private void OnDestroy()
        {
            if (outline != null) Destroy(outline);
        }
    }
}
