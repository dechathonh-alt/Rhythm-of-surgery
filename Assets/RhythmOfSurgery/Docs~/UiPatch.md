# UI and surgery patch

## JSON patch manifest

```json
{
  "editable_root": "Assets/RhythmOfSurgery",
  "git_action": "none",
  "unity_version": "6000.3.27f1",
  "untouched_screens": [
    "ToolPrep",
    "PostOpShop"
  ],
  "patches": [
    {
      "screen": "TitleHeart",
      "file": "Assets/RhythmOfSurgery/Scripts/UI/TitleHeartController.cs",
      "changes": "#FF2A2A light (alpha 0.85) clipped by RectMask2D inside the power button; settings and sound edges alpha 0.25, 2 px"
    },
    {
      "screen": "CaseDrawer",
      "file": "Assets/RhythmOfSurgery/Scripts/UI/CaseDrawerAnimator.cs",
      "changes": "Raised folder art from the zip; +42 px in 0.18 s; preserveAspect and AspectRatioFitter.FitInParent"
    },
    {
      "screen": "CaseDrawer",
      "file": "Assets/RhythmOfSurgery/Scripts/UI/DrawerShapes.cs",
      "changes": "New: folder outlines used to cut the art and to point at it"
    },
    {
      "screen": "FolderInHand",
      "file": "Assets/RhythmOfSurgery/Scripts/UI/FolderInHandController.cs",
      "changes": "Patient profile (portrait, name, age, procedure); profile and both buttons inside one folder rect"
    },
    {
      "screen": "SurgeryOsu",
      "file": "Assets/RhythmOfSurgery/Scripts/UI/SurgeryMonitors.cs",
      "changes": "New: 240x110 profile pop-up and 60 Hz ECG monitor with blood bar"
    },
    {
      "screen": "SurgeryOsu",
      "file": "Assets/RhythmOfSurgery/Scripts/UI/OsuSurgeryClock.cs",
      "changes": "Mistake: #FF0000 flash 0.20 s, 6 px shake, pain face, hurt sound, ECG spike"
    },
    {
      "screen": "SurgeryOsu",
      "file": "Assets/RhythmOfSurgery/Scripts/UI/SurgicalArmPivot.cs",
      "changes": "2x2 hand set, left and right arm, pinch 0.12 s on click"
    },
    {
      "screen": "All",
      "file": "Assets/RhythmOfSurgery/Scripts/Editor/ArtBuilder.cs",
      "changes": "Cuts the new drawer art, title buttons, hands and patient faces"
    },
    {
      "screen": "All",
      "file": "Assets/RhythmOfSurgery/Scripts/Data/GameArtSO.cs",
      "changes": "Fields for the new pictures"
    },
    {
      "screen": "All",
      "file": "Assets/RhythmOfSurgery/Scripts/Data/CaseFileSO.cs",
      "changes": "Added age and procedure"
    },
    {
      "screen": "All",
      "file": "Assets/RhythmOfSurgery/Scripts/UI/ArtUi.cs",
      "changes": "Pictures keep their shape"
    },
    {
      "screen": "TitleHeart",
      "file": "Assets/RhythmOfSurgery/Scripts/UI/UiKit.cs",
      "changes": "Soft light sprite replaces the old glow ring"
    },
    {
      "screen": "SurgeryOsu",
      "file": "Assets/RhythmOfSurgery/Scripts/Audio/CueSynth.cs",
      "changes": "Hurt sound"
    }
  ],
  "verification": {
    "method": "temporary Play Mode script at 1920x1080",
    "errors": 0
  },
  "verification_exit_code": 0
}
```

## Play Mode checklist

Each item passes when it looks as written and the Console shows 0 red errors (exit code 0).

1. **Title:** point at the power button, then the gear and speaker. Pass: red light only inside the power button, faint edge on the other two, zipper text and PLAY still work.
2. **Drawer:** point at each of the 4 folders. Pass: it slides up with a white edge, keeps its shape and does not flicker.
3. **Folder:** pick a case, then click the folder. Pass: face, name, age and operation show; both buttons are on the folder; it shakes once.
4. **Tools:** open Prepare Tools. Pass: looks as before and Start Surgery works.
5. **Mistake:** in surgery, click away from the circle. Pass: red flash, small shake, pain face, sound and a jump on the monitor; the face is calm again in under 1 second.
6. **Hand:** move to the left half, then the right half, and click. Pass: the arm comes from that side, the hand stays on the mouse and pinches.

## Updated C# scripts

### Scripts/UI/TitleHeartController.cs

```csharp
using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>The title: a zippered heart. Unzip it or press Play.</summary>
    public sealed class TitleHeartController : ScreenBase
    {
        public const float HoverTilt = 6f;
        public const float TiltSmoothSeconds = 0.15f;
        public const float HoverDrop = 18f;
        public static readonly Color32 ExitGlow = new Color32(0xFF, 0x2A, 0x2A, 255);
        /// <summary>How bright the light inside the power button gets.</summary>
        public const float LedAlpha = 0.85f;
        /// <summary>The faint edge round the settings and sound buttons.</summary>
        public const float IconGlowAlpha = 0.25f;
        public const float IconGlowPixels = 2f;
        /// <summary>The red face of the power button on the picture, in source pixels.</summary>
        private static readonly Rect PowerFace = new Rect(793f, 700f, 84f, 73f);
        private const float UnzipSeconds = 0.35f;

        // Places on the title picture, in source pixels.
        private static readonly Vector2 HeartCentre = new Vector2(833f, 483f);
        private static readonly Vector2 HeartRadius = new Vector2(230f, 188f);
        private static readonly Rect ZipperArea = new Rect(800f, 355f, 70f, 315f);
        private static readonly Vector2 ExitSpot = new Vector2(835f, 738f);
        private static readonly Vector2 GearSpot = new Vector2(1352f, 174f);
        private static readonly Vector2 SpeakerSpot = new Vector2(1358f, 268f);
        private const float PullTopY = 392f, PullBottomY = 628f;

        private RectTransform stage, heart, pull, opening;
        private Image led, gearGlow, speakerGlow;
        private Material iconEdge;
        private Text muteText;
        private Vector2 pullRest;
        private float angle, angleVelocity, pullVelocity, pullOffset, pressedAt, grabbedAt;
        private bool overZipper, dragging, leaving;
        private GameObject settings;
        private int volumeBeforeMute = 100;

        public float HeartAngle => angle;
        /// <summary>How far the zip pull is below its rest place, in canvas pixels.</summary>
        public float PullOffset => pullOffset;
        public bool SettingsOpen => settings != null;
        public float ExitGlowAlpha => led.color.a;
        /// <summary>The settings button's edge as it shows now.</summary>
        public float GearGlowAlpha => gearGlow.color.a * IconGlowAlpha;
        /// <summary>The box the power light is clipped to.</summary>
        public RectTransform LedHousing => (RectTransform)led.transform.parent;

        protected override void Build()
        {
            stage = ArtUi.Stage(transform);
            ArtUi.Full(stage, Art.titleBackground);

            BuildLed();
            BuildIconGlows();

            heart = ArtUi.Piece(stage, Art.heart).rectTransform;
            // The dark slit that opens above the pull while the heart is unzipped.
            opening = UiKit.Box(heart, Vector2.zero, Vector2.zero, new Color32(60, 4, 24, 255), UiKit.Circle).rectTransform;
            pull = ArtUi.Piece(heart, Art.zipPull, Art.heart.area.center).rectTransform;
            pullRest = pull.anchoredPosition;
            ArtUi.Piece(stage, Art.titleOverlay);

            UiKit.Button(stage, "PLAY", ArtUi.ToStage(1052f, 742f), new Vector2(230, 84), UiKit.Mint, Play);
            muteText = UiKit.Title(stage, "", 26, ArtUi.ToStage(1358f, 322f), new Vector2(200, 36));
            UiKit.Title(stage, "click or drag the zipper", 26, ArtUi.ToStage(600f, 742f), new Vector2(380, 40));
        }

        /// <summary>
        /// A light inside the power button. The housing clips it, so nothing glows outside the
        /// button, and the white sign is drawn again over it.
        /// </summary>
        private void BuildLed()
        {
            var centre = PowerFace.center;
            var housing = UiKit.Node(stage, ArtUi.ToStage(centre.x, centre.y), PowerFace.size * ArtUi.Scale,
                "PowerHousing");
            housing.gameObject.AddComponent<RectMask2D>();
            var color = (Color)ExitGlow;
            color.a = 0f;
            led = UiKit.Box(housing, Vector2.zero, housing.sizeDelta, color, UiKit.Lamp);
            ArtUi.Piece(stage, Art.powerIcon);
        }

        private void BuildIconGlows()
        {
            var shader = Resources.Load<Shader>("UIOutline");
            if (shader != null)
            {
                iconEdge = new Material(shader);
                iconEdge.SetColor("_OutlineColor", new Color(1f, 1f, 1f, IconGlowAlpha));
                iconEdge.SetFloat("_Width", IconGlowPixels / ArtUi.Scale);
            }
            gearGlow = IconGlow(Art.gearIcon);
            speakerGlow = IconGlow(Art.speakerIcon);
        }

        /// <summary>The button cut out of the picture, only there to carry the edge.</summary>
        private Image IconGlow(ArtPiece piece)
        {
            var image = ArtUi.Piece(stage, piece);
            image.material = iconEdge;
            image.color = new Color(1f, 1f, 1f, 0f);
            return image;
        }

        private void OnDestroy()
        {
            if (iconEdge != null) Destroy(iconEdge);
        }

        private void Update()
        {
            if (stage == null) return;

            var point = ArtUi.ToSource(ArtUi.PointerIn(stage));
            // The heart is tilted, so the pointer is turned back before testing it.
            var turned = (Vector2)(Quaternion.Euler(0, 0, -angle) * (ArtUi.PointerIn(stage) - heart.anchoredPosition))
                         + heart.anchoredPosition;
            var local = ArtUi.ToSource(turned);
            var free = !SettingsOpen && !leaving;

            var overHeart = free && Ellipse(local, HeartCentre, HeartRadius) <= 1f;
            var onZipper = free && (ZipperArea.Contains(local) || dragging);
            if (onZipper && !overZipper) Sfx.Play(CueSynth.Zip);
            overZipper = onZipper;

            var target = overHeart ? (local.x < HeartCentre.x ? HoverTilt : -HoverTilt) : 0f;
            if (dragging) target = 0f;
            angle = Mathf.SmoothDamp(angle, target, ref angleVelocity, TiltSmoothSeconds, Mathf.Infinity, Time.deltaTime);
            heart.localRotation = Quaternion.Euler(0, 0, angle);

            if (!leaving) UpdatePull(local, onZipper);
            UpdateButtons(point, free);
        }

        private void UpdatePull(Vector2 local, bool onZipper)
        {
            var travel = (PullBottomY - PullTopY) * ArtUi.Scale;

            if (onZipper && !dragging && UnifiedInputAdapter.ClickPressed)
            {
                dragging = true;
                pressedAt = local.y;
                grabbedAt = pullOffset;
            }

            if (dragging && UnifiedInputAdapter.ClickHeld)
            {
                var dragged = Mathf.Clamp(grabbedAt + (local.y - pressedAt) * ArtUi.Scale, 0f, travel);
                SetPull(dragged);
                if (dragged >= travel * 0.95f) Play();
                return;
            }

            if (dragging)
            {
                dragging = false;
                // A plain click unzips; so does letting go past half way. A short drag springs back.
                var moved = Mathf.Abs(local.y - pressedAt);
                if (moved < 8f || pullOffset > travel * 0.5f) Play();
                return;
            }

            var rest = onZipper ? HoverDrop : 0f;
            SetPull(Mathf.SmoothDamp(pullOffset, rest, ref pullVelocity, 0.08f, Mathf.Infinity, Time.deltaTime));
        }

        private void SetPull(float offset)
        {
            pullOffset = offset;
            pull.anchoredPosition = pullRest + Vector2.down * offset;

            var gap = Mathf.Max(0f, offset - HoverDrop);
            opening.anchoredPosition = pullRest + Vector2.down * (gap * 0.5f - 6f);
            opening.sizeDelta = new Vector2(Mathf.Min(70f, gap * 0.35f), gap);
        }

        private void UpdateButtons(Vector2 point, bool free)
        {
            var overExit = free && Vector2.Distance(point, ExitSpot) <= 58f;
            var overGear = free && Vector2.Distance(point, GearSpot) <= 50f;
            var overSpeaker = free && Vector2.Distance(point, SpeakerSpot) <= 50f;

            Fade(led, ExitGlow, overExit ? LedAlpha : 0f);
            Fade(gearGlow, Color.white, overGear ? 1f : 0f);
            Fade(speakerGlow, Color.white, overSpeaker ? 1f : 0f);
            muteText.text = GameSettings.MasterVolume == 0 ? "SOUND OFF" : "";

            if (!UnifiedInputAdapter.ClickPressed) return;
            if (overExit) Quit();
            else if (overGear) OpenSettings();
            else if (overSpeaker) ToggleMute();
        }

        private static void Fade(Image image, Color color, float alpha)
        {
            color.a = Mathf.MoveTowards(image.color.a, alpha, Time.deltaTime * 8f);
            image.color = color;
        }

        private static float Ellipse(Vector2 point, Vector2 centre, Vector2 radius)
        {
            var d = point - centre;
            return d.x * d.x / (radius.x * radius.x) + d.y * d.y / (radius.y * radius.y);
        }

        /// <summary>Unzips the heart, then opens the case drawer.</summary>
        public void Play()
        {
            if (leaving || SettingsOpen) return;
            leaving = true;
            dragging = false;
            Sfx.Play(CueSynth.Zip);
            var from = pullOffset;
            var to = (PullBottomY - PullTopY) * ArtUi.Scale;
            UiMotion.Run(this, UnzipSeconds, t => SetPull(Mathf.Lerp(from, to, UiMotion.EaseOut(t))),
                () => Flow.Go(GameState.CaseDrawer));
        }

        public void OpenSettings()
        {
            if (SettingsOpen || leaving) return;
            settings = SettingsPanel.Show(transform, CloseSettings);
        }

        public void CloseSettings()
        {
            if (settings == null) return;
            Destroy(settings);
            settings = null;
        }

        public void ToggleMute()
        {
            if (GameSettings.MasterVolume > 0)
            {
                volumeBeforeMute = GameSettings.MasterVolume;
                GameSettings.MasterVolume = 0;
            }
            else GameSettings.MasterVolume = volumeBeforeMute;
        }

        public void Quit()
        {
            Application.Quit();
#if UNITY_EDITOR
            // Application.Quit does nothing inside the editor.
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        public override void Cancel() => CloseSettings();

        public override void Confirm() => Play();
    }
}
```

### Scripts/UI/CaseDrawerAnimator.cs

```csharp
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
```

### Scripts/UI/DrawerShapes.cs

```csharp
using UnityEngine;

namespace Potter
{
    /// <summary>
    /// The folder outlines on the drawer pictures, in source pixels (1672 x 941, from the top
    /// left), back to front: green, blue, purple, pink. Used to cut the art and to point at it.
    /// </summary>
    public static class DrawerShapes
    {
        /// <summary>Below this row the drawer front covers the folders.</summary>
        public const float FrontTop = 702f;

        /// <summary>Each folder while all of them are down.</summary>
        public static readonly Vector2[][] Rest =
        {
            Shape(441,372, 462,350, 582,349, 596,323, 686,323, 700,349, 1215,349, 1233,372, 1233,480, 441,480),
            Shape(441,450, 462,428, 516,418, 525,414, 775,413, 788,384, 882,383, 896,413, 1227,428, 1236,560, 441,560),
            Shape(430,530, 445,508, 880,505, 893,470, 992,469, 1006,505, 1236,515, 1244,650, 430,650),
            Shape(424,620, 440,596, 598,596, 603,570, 638,575, 640,595, 972,594, 987,557, 1095,556, 1108,593, 1248,604, 1250,702, 424,702)
        };

        /// <summary>Each folder lifted, as drawn on its own picture.</summary>
        public static readonly Vector2[][] Raised =
        {
            Shape(431,372, 440,355, 455,348, 583,345, 583,320, 592,312, 688,312, 697,322, 699,346, 798,346, 806,305,
                820,294, 935,293, 948,300, 957,343, 1215,346, 1232,354, 1240,368, 1218,560, 1216,600, 452,600, 452,555),
            Shape(430,445, 440,425, 450,411, 512,408, 517,397, 590,394, 600,386, 628,386, 636,396, 800,394, 809,374,
                822,361, 940,361, 951,370, 959,396, 1206,398, 1226,408, 1241,428, 1242,452, 1223,610, 1220,650,
                450,650, 448,610),
            Shape(421,498, 430,480, 445,471, 600,468, 602,449, 610,439, 630,439, 638,449, 640,468, 920,467, 932,432,
                945,420, 1058,419, 1071,427, 1081,465, 1228,467, 1244,477, 1249,495, 1233,650, 1232,690, 450,690,
                440,650),
            Shape(419,600, 428,584, 445,575, 572,572, 575,540, 583,532, 603,532, 611,545, 613,569, 940,561, 958,524,
                972,514, 1090,513, 1104,522, 1113,561, 1235,562, 1251,572, 1256,592, 1243,730, 430,730)
        };

        /// <summary>The folders in front of a lifted one, pushed down. The pink folder has none.</summary>
        public static readonly Vector2[][] Front =
        {
            Shape(424,590, 430,572, 445,561, 512,558, 514,517, 654,513, 661,531, 710,531, 712,556, 800,554, 813,515,
                825,504, 937,504, 948,515, 956,554, 1021,553, 1024,520, 1179,536, 1176,557, 1225,559, 1241,574,
                1246,600, 1252,635, 1258,730, 412,730, 416,700, 426,610),
            Shape(422,640, 430,625, 445,615, 510,612, 512,574, 659,571, 663,588, 710,587, 712,611, 933,609, 945,583,
                958,574, 1063,574, 1074,585, 1081,611, 1235,616, 1251,628, 1255,650, 1259,730, 412,730, 418,660),
            Shape(420,690, 428,667, 445,655, 940,648, 955,614, 968,604, 1081,604, 1093,614, 1101,649, 1235,650,
                1251,663, 1254,690, 1258,730, 412,730, 416,700)
        };

        /// <summary>
        /// For each lifted folder, the row where each folder in front of it starts, nearest
        /// the back first.
        /// </summary>
        public static readonly float[][] FrontTops =
        {
            new[] { 504f, 630f, 695f },
            new[] { 574f, 695f },
            new[] { 604f },
            new float[0]
        };

        private static Vector2[] Shape(params int[] values)
        {
            var points = new Vector2[values.Length / 2];
            for (var i = 0; i < points.Length; i++) points[i] = new Vector2(values[i * 2], values[i * 2 + 1]);
            return points;
        }
    }
}
```

### Scripts/UI/FolderInHandController.cs

```csharp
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
            UiKit.Button(folder, "Back  (Esc)", new Vector2(-430, -310), new Vector2(226, 68), UiKit.Cream, Cancel);
            UiKit.Button(folder, "Prepare Tools  (Enter)", new Vector2(246, -290), new Vector2(400, 72), UiKit.Mint,
                Confirm);
            Sfx.Play(CueSynth.Incision);
        }

        /// <summary>The patient's picture and details, on the left cover.</summary>
        private void BuildProfile()
        {
            var file = Flow.SelectedCase;
            var fill = UiKit.Card(folder, new Vector2(-355, 172), new Vector2(380, 344), UiKit.Cream);
            Fit(fill.transform, "PATIENT PROFILE", 24, 143, 34, UiKit.Grape);

            var face = UiKit.Box(fill.transform, new Vector2(0, 45), new Vector2(150, 150), Color.white,
                Art.Portrait(file.caseId, false));
            face.preserveAspect = true;
            face.enabled = face.sprite != null;

            Fit(fill.transform, file.patientName, 36, -54, 44, UiKit.Ink);
            Fit(fill.transform, $"Age {file.age}", 24, -92, 30, UiKit.Ink);
            Fit(fill.transform, file.procedure, 28, -129, 36, UiKit.Red);
        }

        /// <summary>The rest of the case, written on the paper.</summary>
        private void BuildCaseNotes()
        {
            var file = Flow.SelectedCase;
            var track = TrackListSO.Load().tracks[DifficultyRules.Index(file.difficulty)];
            var record = SaveStore.Read().records.Find(r => r.caseId == file.caseId);
            var best = record != null && record.status == CaseStatus.Completed ? $"{record.bestScore}%" : "-";
            var window = Mathf.RoundToInt((float)(DifficultyRules.Window(file.difficulty) * 1000.0));

            var page = UiKit.Node(folder, new Vector2(246, 40), new Vector2(500, 500), "Page");
            page.localRotation = Quaternion.Euler(0, 0, PaperAngle);

            Fit(page, "CASE NOTES", 30, 230, 40, UiKit.Grape);
            Fit(page, file.condition, 34, 160, 80, UiKit.Ink);
            Fit(page, $"Difficulty:  {DifficultyRules.Name(file.difficulty)}", 34, 70, 44, UiKit.Ink);
            Fit(page, $"Hit window:  {window} ms", 30, 20, 40, UiKit.Ink);
            Fit(page, $"Song:  {track.title}", 30, -35, 40, UiKit.Ink);
            Fit(page, $"Beat:  {track.bpm:0} bpm", 30, -80, 40, UiKit.Ink);
            Fit(page, $"Best accuracy:  {best}", 30, -135, 40, UiKit.Ink);
            Fit(page, "No questions. Cash only.", 24, -205, 32, UiKit.Red);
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
```

### Scripts/UI/SurgeryMonitors.cs

```csharp
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>
    /// A heart monitor line. A new sample is taken every 1/60 s of song time, so it stays in
    /// step with the music whatever the frame rate is.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class EcgTrace : MaskableGraphic
    {
        public const int SampleHz = 60;
        private const int Length = SampleHz * 3;
        private const float Thickness = 3f;
        private const float SpikeSeconds = 0.35f;

        /// <summary>The pain spike as (time from 0 to 1, height). A normal R peak is 1.</summary>
        private static readonly Vector2[] Jag =
        {
            new Vector2(0f, 0f), new Vector2(0.1f, 1.6f), new Vector2(0.22f, -1.1f), new Vector2(0.36f, 1.4f),
            new Vector2(0.5f, -0.9f), new Vector2(0.66f, 0.9f), new Vector2(0.82f, -0.4f), new Vector2(1f, 0f)
        };

        private readonly float[] samples = new float[Length];
        private int head; // the oldest sample, and the next one to be written
        private long last;
        private bool started, flat;
        private double beatSeconds, firstBeat, spikeAt = double.NegativeInfinity;

        public long SamplesWritten { get; private set; }

        public float LastPeak
        {
            get
            {
                var peak = 0f;
                foreach (var sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
                return peak;
            }
        }

        public bool Flat
        {
            get => flat;
            set
            {
                if (flat == value) return;
                flat = value;
                if (!flat) return;
                Array.Clear(samples, 0, samples.Length);
                SetVerticesDirty();
            }
        }

        public void Setup(double beatSeconds, double firstBeat)
        {
            this.beatSeconds = beatSeconds;
            this.firstBeat = firstBeat;
            spikeAt = double.NegativeInfinity;
            flat = false;
            started = false;
            head = 0;
            SamplesWritten = 0;
            Array.Clear(samples, 0, samples.Length);
            SetVerticesDirty();
        }

        public void Advance(double songTime)
        {
            var target = (long)Math.Floor(songTime * SampleHz);
            if (!started || target < last)
            {
                started = true;
                last = target - 1;
            }
            if (target == last) return;
            if (target - last > Length) last = target - Length;

            for (var k = last + 1; k <= target; k++)
            {
                samples[head] = Sample(k / (double)SampleHz);
                head = (head + 1) % Length;
                SamplesWritten++;
            }
            last = target;
            SetVerticesDirty();
        }

        public void Spike(double songTime) => spikeAt = songTime;

        /// <summary>The heart's P, QRS and T shape, with the R peak (1) on each beat of the song.</summary>
        public static float Wave(double songTime, double beatSeconds, double firstBeat)
        {
            if (beatSeconds <= 0) return 0f;
            var beats = (songTime - firstBeat) / beatSeconds;
            if (beats < -0.5) return 0f;

            var phase = beats - Math.Floor(beats + 0.5); // -0.5 to 0.5, 0 on the beat
            var seconds = phase * beatSeconds;
            // The sample nearest to the beat always gets the full peak.
            if (Math.Abs(seconds) <= 0.5 / SampleHz) return 1f;
            if (seconds < 0 && seconds > -0.04) return -0.18f;
            if (seconds > 0 && seconds < 0.045) return -0.35f;
            return Bump((float)phase, -0.2f, 0.07f, 0.16f) + Bump((float)phase, 0.3f, 0.12f, 0.3f);
        }

        private static float Bump(float x, float centre, float halfWidth, float height)
        {
            var d = (x - centre) / halfWidth;
            return Mathf.Abs(d) >= 1f ? 0f : height * 0.5f * (1f + Mathf.Cos(d * Mathf.PI));
        }

        private float Sample(double time)
        {
            if (flat) return 0f;
            var u = (float)((time - spikeAt) / SpikeSeconds);
            if (u < 0f || u >= 1f) return Wave(time, beatSeconds, firstBeat);

            for (var i = 1; i < Jag.Length; i++)
                if (u <= Jag[i].x)
                    return Mathf.Lerp(Jag[i - 1].y, Jag[i].y, Mathf.InverseLerp(Jag[i - 1].x, Jag[i].x, u));
            return 0f;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var area = GetPixelAdjustedRect();
            var half = Thickness * 0.5f;
            var step = area.width / (Length - 1);
            var zero = area.yMin + area.height * 0.4f;
            var unit = area.height * 0.34f;
            var tint = (Color32)color;

            var from = Point(0);
            for (var i = 1; i < Length; i++)
            {
                var to = Point(i);
                var along = (to - from).normalized * half;
                var side = new Vector2(-along.y, along.x);
                var v = vh.currentVertCount;
                // Each piece runs a little past its ends, so the corners have no gaps.
                vh.AddVert(from - along - side, tint, Vector2.zero);
                vh.AddVert(from - along + side, tint, Vector2.zero);
                vh.AddVert(to + along + side, tint, Vector2.zero);
                vh.AddVert(to + along - side, tint, Vector2.zero);
                vh.AddTriangle(v, v + 1, v + 2);
                vh.AddTriangle(v + 2, v + 3, v);
                from = to;
            }

            Vector2 Point(int i)
            {
                var y = zero + samples[(head + i) % Length] * unit;
                return new Vector2(area.xMin + i * step, Mathf.Clamp(y, area.yMin + half, area.yMax - half));
            }
        }
    }

    /// <summary>The patient pop-up in the top-left corner and the heart monitor in the top-right.</summary>
    public sealed class SurgeryHud : MonoBehaviour
    {
        private const float Margin = 24f;
        private const float PainSeconds = 0.6f;
        private const float BarWidth = 330f;
        /// <summary>Above the blood on the camera lens, so it never hides the patient's face.</summary>
        private const int SortingOrder = 60;
        private static readonly Vector2 CardSize = new Vector2(240, 110);
        private static readonly Vector2 MonitorSize = new Vector2(440, 200);
        private static readonly Color32 Screen = new Color32(14, 40, 46, 255);
        private static readonly Color32 TraceColor = new Color32(80, 245, 190, 255);

        private RectTransform popup, bloodFill;
        private Image portrait;
        private Sprite calm, pain;
        private Text rate, vitals;
        private EcgTrace trace;
        private double painUntil;

        public bool ShowingPain { get; private set; }
        public Vector2 PopupSize => popup.sizeDelta;
        public EcgTrace Trace => trace;

        public static SurgeryHud Create(Transform parent, CaseFileSO file, Sprite calmPortrait, Sprite painPortrait,
            float bpm, double firstBeat)
        {
            var hud = UiKit.Fill(parent, "SurgeryHud").gameObject.AddComponent<SurgeryHud>();
            var canvas = hud.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = SortingOrder;
            hud.calm = calmPortrait;
            hud.pain = painPortrait != null ? painPortrait : calmPortrait;
            hud.BuildPopup(file);
            hud.BuildMonitor(bpm, firstBeat);
            return hud;
        }

        /// <summary>Call every frame with the song position.</summary>
        public void Tick(double songTime, float bloodPercent, string vitalsText)
        {
            trace.Advance(songTime);
            bloodFill.sizeDelta = new Vector2(BarWidth * Mathf.Clamp01(bloodPercent / 100f), 12);
            vitals.text = vitalsText;
            if (ShowingPain && songTime >= painUntil) ShowPortrait(false);
        }

        /// <summary>A mistake: the patient's face changes and the trace jumps.</summary>
        public void Hurt(double songTime)
        {
            painUntil = songTime + PainSeconds;
            trace.Spike(songTime);
            ShowPortrait(true);
        }

        public void Flatline()
        {
            trace.Flat = true;
            rate.text = "0 BPM";
            rate.color = UiKit.Red;
        }

        private void BuildPopup(CaseFileSO file)
        {
            var fill = UiKit.Card(transform, Vector2.zero, CardSize, UiKit.Cream);
            popup = (RectTransform)fill.transform.parent;
            popup.anchorMin = popup.anchorMax = new Vector2(0, 1);
            popup.anchoredPosition = new Vector2(Margin + CardSize.x * 0.5f, -Margin - CardSize.y * 0.5f);

            portrait = UiKit.Box(fill.transform, new Vector2(-68, 0), new Vector2(80, 80), Color.white);
            portrait.preserveAspect = true;
            ShowPortrait(false);

            var operation = string.IsNullOrEmpty(file.procedure) ? file.condition : file.procedure;
            Fit(UiKit.Label(fill.transform, file.patientName, 22, new Vector2(42, 28), new Vector2(132, 30)));
            Fit(UiKit.Label(fill.transform, $"Age {file.age}", 18, new Vector2(42, 3), new Vector2(132, 22)));
            var procedure = UiKit.Label(fill.transform, operation, 18, new Vector2(42, -27), new Vector2(132, 36));
            Fit(procedure);
            procedure.color = UiKit.Grape;

            UiMotion.Run(this, 0.3f,
                t => popup.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, UiMotion.EaseOut(t)));
        }

        private static void Fit(Text text)
        {
            text.color = UiKit.Ink;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 9;
            text.resizeTextMaxSize = text.fontSize;
        }

        private void ShowPortrait(bool hurting)
        {
            ShowingPain = hurting;
            var sprite = hurting ? pain : calm;
            portrait.sprite = sprite;
            // With no picture a plain block stands in; it turns red with pain.
            portrait.color = sprite != null ? Color.white : hurting ? (Color)UiKit.Red : (Color)UiKit.Grape;
        }

        private void BuildMonitor(float bpm, double firstBeat)
        {
            var fill = UiKit.Card(transform, Vector2.zero, MonitorSize, Screen);
            var edge = (RectTransform)fill.transform.parent;
            edge.anchorMin = edge.anchorMax = Vector2.one;
            edge.anchoredPosition = -MonitorSize * 0.5f - new Vector2(Margin, Margin);

            rate = UiKit.Label(fill.transform, $"{bpm:0} BPM", 30, new Vector2(-135, 70), new Vector2(140, 38));
            rate.color = TraceColor;
            rate.alignment = TextAnchor.MiddleLeft;
            vitals = UiKit.Label(fill.transform, "", 16, new Vector2(70, 70), new Vector2(260, 40));
            vitals.resizeTextForBestFit = true;
            vitals.resizeTextMinSize = 9;
            vitals.resizeTextMaxSize = 16;
            vitals.alignment = TextAnchor.MiddleRight;

            var window = UiKit.Node(fill.transform, new Vector2(0, 0), new Vector2(404, 100), "EcgWindow");
            window.gameObject.AddComponent<RectMask2D>();
            var line = UiKit.Fill(window, "Ecg");
            trace = line.gameObject.AddComponent<EcgTrace>();
            trace.color = TraceColor;
            trace.raycastTarget = false;
            trace.Setup(bpm > 0 ? 60.0 / bpm : 0.0, firstBeat);

            UiKit.Label(fill.transform, "BLOOD", 16, new Vector2(-170, -70), new Vector2(64, 24));
            var back = UiKit.Box(fill.transform, new Vector2(35, -70), new Vector2(BarWidth + 6, 18),
                new Color32(80, 40, 96, 255));
            bloodFill = UiKit.Box(back.transform, new Vector2(3, 0), new Vector2(BarWidth, 12), UiKit.Red).rectTransform;
            bloodFill.anchorMin = bloodFill.anchorMax = bloodFill.pivot = new Vector2(0, 0.5f);
        }
    }
}
```

### Scripts/UI/OsuSurgeryClock.cs

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Potter
{
    /// <summary>
    /// The surgery. Circles appear at random places and are timed against the song's
    /// AudioSettings.dspTime position. Nothing here counts frames to keep the beat.
    /// </summary>
    public sealed class OsuSurgeryClock : ScreenBase
    {
        /// <summary>How long a circle is on screen before its beat.</summary>
        public const float ApproachSeconds = 1.2f;
        private const float CircleSize = 150f;
        private const float RingStartScale = 3f;
        /// <summary>How far the pointer may stray while dragging or holding, in circle sizes.</summary>
        private const float SliderFollowRadius = 0.9f;
        private const float HoldRadius = 0.75f;
        private const float EndPause = 2f;
        /// <summary>The red flash and the small shake after a mistake.</summary>
        public const float HurtSeconds = 0.2f;
        public const float HurtShakePixels = 6f;
        private const float FlashAlpha = 0.45f;
        private static readonly Color HurtColor = new Color32(0xFF, 0x00, 0x00, 255);

        private static readonly Color32[] NumberColors =
        {
            new Color32(56, 189, 248, 255), new Color32(45, 212, 191, 255),
            new Color32(167, 139, 250, 255), new Color32(251, 191, 36, 255)
        };

        private sealed class Circle
        {
            public RectTransform root, ring, fill;
            public CanvasGroup group, trackGroup;
            public SurgeryNote note;
        }

        private readonly List<Circle> circles = new List<Circle>();
        private readonly List<Image> toolBoxes = new List<Image>();
        private readonly List<Text> toolStates = new List<Text>();
        private readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();
        private readonly SongClock clock = new SongClock();

        private CaseFileSO file;
        private Track track;
        private SurgeryChart chart;
        private SurgerySim sim;
        private ToolBelt belt;
        private RectTransform world, decals, field, ball, heartOrgan;
        private RectTransform[] lungs;
        private SurgicalArmPivot arm;
        private CameraLens lens;
        private SurgeryHud hud;
        private Image flash;
        private Text feedback, alert, progress, combo, center;
        private float shakeLeft, shakeSeconds = SurgeryFx.ShakeSeconds, shakePixels, flashLeft;
        private float circleScale = 1f, endingFor;
        private bool ending, left;

        /// <summary>Set before the screen opens to get the same circle places again. Used by tests.</summary>
        public static int? NextSeed;

        public SurgerySim Sim => sim;
        public SurgeryChart Chart => chart;
        public SurgicalArmPivot Arm => arm;
        public double SongTime => clock.Now;
        public float ShakeLeft => shakeLeft;
        /// <summary>How far the current shake may move the picture, in canvas pixels.</summary>
        public float ShakePixels => shakePixels;
        public float FlashAlphaNow => flash.color.a;
        public SurgeryHud Hud => hud;
        /// <summary>Mistakes shown so far: missed notes and clicks that hit nothing.</summary>
        public int Hurts { get; private set; }
        public float HeartScale => heartOrgan.localScale.x;
        public RectTransform CircleRect(int i) => circles[i].root;

        protected override void Build()
        {
            file = Flow.SelectedCase;
            track = TrackListSO.Load().tracks[DifficultyRules.Index(file.difficulty)];
            var seed = NextSeed ?? Environment.TickCount;
            NextSeed = null;
            chart = SurgeryChart.Generate(track.bpm, track.firstBeat, file.difficulty, track.clip.length, seed);
            sim = new SurgerySim(chart, new SurgeryRun());
            sim.Judged += ShowHit;
            sim.HoldStarted += ShowHoldStart;
            sim.OrganFailed += ShowOrganFailed;
            belt = ToolBelt.FromSave();
            var catalog = ToolCatalogSO.Load();
            foreach (var tool in catalog.Tools) icons[tool.toolId] = tool.icon;

            BuildWorld();
            BuildHud();
            lens = new CameraLens();

            var music = Flow.Music;
            music.Stop();
            music.clip = track.clip;
            music.loop = false;
            clock.Play(music, 0);
        }

        private void BuildWorld()
        {
            // Everything in here shakes. The text on top of it does not.
            world = UiKit.Fill(transform, "World");
            var stage = ArtUi.Stage(world);
            ArtUi.Full(stage, Art.surgeryBackground);
            lungs = new RectTransform[Art.lungs.Length];
            for (var i = 0; i < lungs.Length; i++) lungs[i] = ArtUi.Piece(stage, Art.lungs[i]).rectTransform;
            heartOrgan = ArtUi.Piece(stage, Art.heartOrgan).rectTransform;

            // Over the patient and under the circles, so the flash never hides the next beat.
            flash = UiKit.Fill(world, "HurtFlash").gameObject.AddComponent<Image>();
            flash.raycastTarget = false;
            flash.color = new Color(HurtColor.r, HurtColor.g, HurtColor.b, 0f);

            decals = UiKit.Fill(world, "Decals");
            field = UiKit.Fill(world, "Field");
            Canvas.ForceUpdateCanvases(); // slider tracks need the field's size now
            foreach (var note in chart.Notes) circles.Add(MakeCircle(note));

            ball = UiKit.Box(field, Vector2.zero, Vector2.one * CircleSize * 0.8f, Color.white, UiKit.Ring).rectTransform;
            UiKit.Box(ball, Vector2.zero, Vector2.one * CircleSize * 0.35f, Color.white, UiKit.Circle);
            ball.gameObject.SetActive(false);

            arm = SurgicalArmPivot.Create(world, Art);
        }

        private static void Pin(RectTransform rect, float x, float y)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(x, y);
            rect.anchoredPosition = Vector2.zero;
        }

        private Circle MakeCircle(SurgeryNote note)
        {
            var color = NumberColors[note.number - 1];

            var root = UiKit.Node(field, Vector2.zero, Vector2.one * CircleSize, "Circle");
            Pin(root, note.x, note.y);
            root.SetAsFirstSibling(); // the earlier circle is drawn on top
            UiKit.Box(root, Vector2.zero, root.sizeDelta, UiKit.Outline, UiKit.Circle);
            UiKit.Box(root, Vector2.zero, root.sizeDelta * 0.92f, Color.white, UiKit.Circle);
            UiKit.Box(root, Vector2.zero, root.sizeDelta * 0.8f, color, UiKit.Circle);
            RectTransform fill = null;
            if (note.type == NoteType.ClampHold)
            {
                fill = UiKit.Box(root, Vector2.zero, root.sizeDelta * 0.8f, new Color32(255, 255, 255, 170), UiKit.Circle)
                    .rectTransform;
                fill.localScale = Vector3.zero;
            }
            UiKit.Title(root, note.number.ToString(), 60, Vector2.zero, root.sizeDelta);
            if (note.type != NoteType.Tap)
                UiKit.Title(root, note.type == NoteType.IncisionSlider ? "DRAG" : "HOLD", 24,
                    new Vector2(0, -44), new Vector2(120, 30));
            var ring = UiKit.Box(root, Vector2.zero, root.sizeDelta, color, UiKit.Ring).rectTransform;
            var group = root.gameObject.AddComponent<CanvasGroup>();
            root.gameObject.SetActive(false);

            CanvasGroup trackGroup = null;
            if (note.type == NoteType.IncisionSlider)
            {
                var size = field.rect.size;
                var trackNode = UiKit.Fill(field, "Track");
                trackNode.SetAsFirstSibling(); // under its own circle
                var start = new Vector2(note.x, note.y);
                var end = new Vector2(note.endX, note.endY);
                var way = Vector2.Scale(end - start, size);
                var line = UiKit.Box(trackNode, Vector2.zero, new Vector2(way.magnitude, 40),
                    new Color32(color.r, color.g, color.b, 170)).rectTransform;
                Pin(line, (start.x + end.x) * 0.5f, (start.y + end.y) * 0.5f);
                line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
                var cap = UiKit.Box(trackNode, Vector2.zero, Vector2.one * CircleSize * 0.55f,
                    new Color32(color.r, color.g, color.b, 220), UiKit.Circle).rectTransform;
                Pin(cap, end.x, end.y);
                trackGroup = trackNode.gameObject.AddComponent<CanvasGroup>();
                trackNode.gameObject.SetActive(false);
            }

            return new Circle { root = root, ring = ring, fill = fill, group = group, trackGroup = trackGroup, note = note };
        }

        private void BuildHud()
        {
            hud = SurgeryHud.Create(transform, file, Art.Portrait(file.caseId, false),
                Art.Portrait(file.caseId, true), (float)track.bpm, track.firstBeat);
            var song = UiKit.Title(transform, $"{track.title}  -  {DifficultyRules.Name(file.difficulty)}", 22,
                Vector2.zero, new Vector2(520, 30));
            Pin(song.rectTransform, 0f, 1f);
            song.rectTransform.anchoredPosition = new Vector2(284, -154);
            song.alignment = TextAnchor.MiddleLeft;

            alert = Anchored(UiKit.Title(transform, "", 34, Vector2.zero, new Vector2(1500, 50)), 0.5f, 0.8f);
            alert.color = UiKit.Gold;
            center = Anchored(UiKit.Title(transform, "", 90, Vector2.zero, new Vector2(1500, 140)), 0.5f, 0.56f);
            feedback = Anchored(UiKit.Title(transform, "", 44, Vector2.zero, new Vector2(900, 56)), 0.5f, 0.17f);
            combo = Anchored(UiKit.Title(transform, "", 64, Vector2.zero, new Vector2(320, 90)), 0.09f, 0.12f);
            progress = Anchored(UiKit.Title(transform, "", 26, Vector2.zero, new Vector2(360, 70)), 0.1f, 0.045f);

            for (var i = 0; i < belt.Count; i++)
            {
                var x = (i - (belt.Count - 1) * 0.5f) * 190f;
                var slot = UiKit.Card(transform, Vector2.zero, new Vector2(180, 100), UiKit.Cream);
                var edge = (RectTransform)slot.transform.parent;
                edge.anchorMin = edge.anchorMax = new Vector2(0.5f, 0f);
                edge.anchoredPosition = new Vector2(x, 62);
                var icon = UiKit.Box(slot.transform, new Vector2(-44, 0), new Vector2(64, 64), Color.white, belt[i].icon);
                icon.preserveAspect = true;
                icon.enabled = belt[i].icon != null;
                UiKit.Label(slot.transform, (i + 1).ToString(), 34, new Vector2(42, 18), new Vector2(80, 40)).color = UiKit.Ink;
                toolBoxes.Add(slot);
                toolStates.Add(UiKit.Label(slot.transform, "", 20, new Vector2(42, -20), new Vector2(90, 30)));
            }
        }

        private static Text Anchored(Text text, float x, float y)
        {
            Pin(text.rectTransform, x, y);
            return text;
        }

        private void Update()
        {
            if (sim == null || left) return;

            var now = clock.Now;
            ScreenEffects(now);

            if (ending)
            {
                EndTick();
                return;
            }

            var judgeTime = now - GameSettings.HitOffsetMs / 1000.0;
            ApplyTools(now);

            // Clicks are read before late notes expire, so a click on the last frame still counts.
            var pointer = UnifiedInputAdapter.PointerPosition;
            var clicked = UnifiedInputAdapter.HitPressed;
            if (clicked && !sim.Holding) Click(judgeTime, pointer);
            if (sim.Holding)
                sim.Hold(judgeTime, UnifiedInputAdapter.HitHeld && PointerOnHold(sim.HeldIndex, pointer, now));
            sim.Tick(judgeTime);

            Refresh(now);
            arm.Follow(pointer, clicked);

            var last = chart.Notes.Count == 0 ? 0 : chart.Notes[chart.Notes.Count - 1].EndTime;
            if (sim.Lost) BeginEnd("PATIENT LOST", UiKit.Red);
            else if (sim.Finished && now > last + 0.8) BeginEnd("SURGERY DONE", UiKit.Mint);
        }

        // ---- rules on screen -------------------------------------------------

        private void Click(double judgeTime, Vector2 pointer)
        {
            var note = sim.Run.nextNote;
            if (PointerOver(note, pointer)) sim.Press(judgeTime);
            // Nothing took the click: it was beside the circle, or much too early.
            if (sim.Run.nextNote == note && !sim.Holding) Hurt();
        }

        /// <summary>What the patient does about a mistake. It does not change the score.</summary>
        private void Hurt()
        {
            Hurts++;
            flashLeft = HurtSeconds;
            Shake(HurtShakePixels, HurtSeconds);
            hud.Hurt(clock.Now);
            Sfx.Play(CueSynth.Hurt);
        }

        /// <summary>The number keys. A tool that would do nothing is not spent.</summary>
        public override void Number(int key)
        {
            var slot = key - 1;
            var now = clock.Now;
            if (ending || !belt.CanUse(slot, now)) return;

            var id = belt[slot].toolId;
            if (id == ToolIds.Scissors)
            {
                var blood = Math.Min(sim.Run.combo, ToolRules.ScissorsMaxBlood);
                if (blood <= 0 || sim.Run.blood >= 100f) return;
                sim.RestoreBlood(blood);
            }
            if (id == ToolIds.Hemostat)
            {
                if (sim.Run.blood >= 100f) return;
                sim.RestoreBlood(ToolRules.HemostatBlood);
            }
            belt.Use(slot, now);
            Sfx.Play(CueSynth.Clamp);
        }

        private void ApplyTools(double now)
        {
            sim.BloodPerMiss = belt.IsActive(ToolIds.SuctionTip, now)
                ? ToolRules.SuctionBloodPerMiss : SurgeryRules.BloodLostPerMiss;
            sim.GoodCountsAsPerfect = belt.IsActive(ToolIds.BoneSaw, now);

            var scale = belt.IsActive(ToolIds.Forceps, now) ? ToolRules.ForcepsCircleScale : 1f;
            if (scale != circleScale)
            {
                circleScale = scale;
                foreach (var circle in circles) circle.root.localScale = Vector3.one * scale;
            }

            for (var i = 0; i < toolStates.Count; i++)
            {
                var active = belt.ActiveLeft(i, now);
                var wait = belt.RechargeLeft(i, now);
                toolStates[i].text = active > 0f ? $"ON {Mathf.CeilToInt(active)}s"
                    : wait > 0f ? $"{Mathf.CeilToInt(wait)}s" : "ready";
                toolStates[i].color = wait > 0f ? UiKit.Grape : new Color32(24, 140, 90, 255);
                toolBoxes[i].color = active > 0f ? (Color)UiKit.Mint : UiKit.Cream;
            }
        }

        /// <summary>True if the screen position is on that note's circle.</summary>
        public bool PointerOver(int index, Vector2 screenPosition) =>
            index >= 0 && index < circles.Count && circles[index].root.gameObject.activeSelf
            && RectTransformUtility.ScreenPointToLocalPointInRectangle(circles[index].root, screenPosition, null, out var local)
            && local.magnitude <= CircleSize * 0.55f;

        /// <summary>True if the pointer is still on the slider ball or the held circle.</summary>
        private bool PointerOnHold(int index, Vector2 screenPosition, double songTime)
        {
            var circle = circles[index];
            var radius = circle.note.type == NoteType.IncisionSlider ? SliderFollowRadius : HoldRadius;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(field, screenPosition, null, out var local)
                   && Vector2.Distance(local, InField(BallPlace(circle.note, songTime)))
                   <= CircleSize * radius * circleScale;
        }

        private Vector2 InField(Vector2 viewport) => Vector2.Scale(viewport - field.pivot, field.rect.size);

        /// <summary>Where a held note's target is now, as a viewport point. A hold does not move.</summary>
        private static Vector2 BallPlace(SurgeryNote note, double songTime) =>
            Vector2.Lerp(new Vector2(note.x, note.y), new Vector2(note.endX, note.endY), Held(note, songTime));

        private static float Held(SurgeryNote note, double songTime) =>
            note.duration <= 0 ? 0f : Mathf.Clamp01((float)((songTime - note.time) / note.duration));

        private void Refresh(double songTime)
        {
            var run = sim.Run;
            var held = sim.HeldIndex;
            for (var i = 0; i < circles.Count; i++)
            {
                var circle = circles[i];
                var until = (float)(circle.note.time - songTime);
                var visible = i >= run.nextNote && until <= ApproachSeconds;
                circle.root.gameObject.SetActive(visible);
                if (circle.trackGroup != null) circle.trackGroup.gameObject.SetActive(visible);
                if (!visible) continue;

                var alpha = Mathf.Clamp01((ApproachSeconds - until) / 0.3f);
                circle.group.alpha = alpha;
                if (circle.trackGroup != null) circle.trackGroup.alpha = alpha;
                circle.ring.localScale = Vector3.one * Mathf.Lerp(1f, RingStartScale, until / ApproachSeconds);
                if (circle.fill != null)
                    circle.fill.localScale = Vector3.one * (i == held ? Held(circle.note, songTime) : 0f);
            }

            var dragging = held >= 0 && circles[held].note.type == NoteType.IncisionSlider;
            ball.gameObject.SetActive(dragging);
            if (dragging)
            {
                var place = BallPlace(circles[held].note, songTime);
                Pin(ball, place.x, place.y);
                ball.localScale = Vector3.one * circleScale;
            }

            if (run.nextNote < circles.Count && icons.TryGetValue(circles[run.nextNote].note.tool, out var icon))
                arm.HoldTool(icon);

            var patient = sim.Vitals;
            hud.Tick(songTime, run.blood,
                $"Blood {patient.BloodVolumeMl:0} ml\nAnesthesia {patient.AnesthesiaPct:0}%");
            combo.text = run.combo > 1 ? $"{run.combo}x" : "";
            progress.text = $"Accuracy {run.Accuracy(run.nextNote)}%\nNote {run.nextNote}/{circles.Count}";
            alert.text = run.organActive
                ? $"ORGAN FAILING!  {SurgeryRules.OrganHitsNeeded - run.organHits} good hits in a row  -  " +
                  $"{Mathf.Max(0f, (float)(run.organDeadline - songTime)):0.0} s"
                : "";
            var untilFirst = circles.Count > 0 ? circles[0].note.time - songTime : 0;
            center.text = run.nextNote == 0 && untilFirst > ApproachSeconds ? "GET READY" : "";
        }

        // ---- effects ----------------------------------------------------------

        private void ScreenEffects(double songTime)
        {
            var delta = Time.deltaTime;
            shakeLeft = Mathf.Max(0f, shakeLeft - delta);
            var reach = shakePixels * (shakeLeft / shakeSeconds);
            world.anchoredPosition = shakeLeft > 0f ? Random.insideUnitCircle * reach : Vector2.zero;

            flashLeft = Mathf.Max(0f, flashLeft - delta);
            flash.color = new Color(HurtColor.r, HurtColor.g, HurtColor.b, FlashAlpha * (flashLeft / HurtSeconds));

            // The organs kick on each beat of the song.
            var beats = (songTime - chart.FirstBeat) / chart.BeatSeconds;
            var kick = beats < 0 ? 0f : Mathf.Exp(-6f * (float)(beats - Math.Floor(beats)));
            // More than 6% and the upper lungs cover the ribs.
            heartOrgan.localScale = Vector3.one * (1f + 0.06f * kick);
            var breath = beats < 0 ? 0f : 0.5f - 0.5f * Mathf.Cos((float)(beats % 2.0) * Mathf.PI);
            foreach (var lung in lungs) lung.localScale = Vector3.one * (1f + 0.045f * breath);

            lens.Tick(delta);
        }

        private void Shake(float pixels, float seconds)
        {
            shakePixels = pixels;
            shakeSeconds = seconds;
            shakeLeft = seconds;
        }

        private void ShowOrganFailed()
        {
            feedback.text = $"ORGAN DAMAGED  -{SurgeryRules.OrganFailBloodLost:0}% blood";
            feedback.color = UiKit.Red;
            Shake(SurgeryFx.ShakeAmplitude * SurgeryFx.ShakePixelsPerUnit, SurgeryFx.ShakeSeconds);
            lens.Splat();
        }

        private void ShowHoldStart(int index)
        {
            var note = circles[index].note;
            if (note.type == NoteType.IncisionSlider)
            {
                Sfx.Play(CueSynth.Incision);
                Splat(new Vector2(note.x, note.y), 110f);
                Splat(new Vector2(note.endX, note.endY), 70f);
            }
            else Sfx.Play(CueSynth.Clamp);
        }

        private void ShowHit(HitResult hit)
        {
            var word = hit.grade.ToString().ToUpperInvariant();
            var color = UiKit.GradeColor(hit.grade);
            feedback.text = double.IsNaN(hit.error) ? word : $"{word}  {hit.error * 1000:+0;-0;0} ms";
            feedback.color = color;

            // A miss gets the patient's cry instead, from Hurt below.
            if (hit.grade != HitGrade.Miss)
                Sfx.Play(hit.grade == HitGrade.Perfect ? CueSynth.Perfect : CueSynth.Good);

            var note = circles[hit.noteIndex].note;
            var at = hit.grade == HitGrade.Miss ? new Vector2(note.x, note.y) : new Vector2(note.endX, note.endY);
            Burst(at, word, color);
            if (hit.grade != HitGrade.Miss) return;

            Hurt();
            Splat(at, 170f);
            lens.Splat();
        }

        /// <summary>A blood decal on the patient that fades away.</summary>
        private void Splat(Vector2 viewport, float size)
        {
            var node = UiKit.Node(decals, Vector2.zero, Vector2.one * size, "Blood");
            Pin(node, viewport.x, viewport.y);
            var dark = SurgeryFx.BloodColor;
            UiKit.Box(node, Vector2.zero, new Vector2(size * 0.6f, size * 0.5f), dark, UiKit.Circle);
            for (var i = 0; i < 9; i++)
            {
                var spot = Random.insideUnitCircle * size * 0.55f;
                UiKit.Box(node, spot, Vector2.one * Random.Range(size * 0.08f, size * 0.26f), dark, UiKit.Circle);
            }
            var group = node.gameObject.AddComponent<CanvasGroup>();
            UiMotion.Run(this, 3.5f, t => group.alpha = 0.85f * (1f - t * t), () => Destroy(node.gameObject));
        }

        /// <summary>The grade floats up from the circle.</summary>
        private void Burst(Vector2 viewport, string word, Color color)
        {
            var root = UiKit.Node(field, Vector2.zero, Vector2.one * CircleSize, "Burst");
            Pin(root, viewport.x, viewport.y);
            var ring = UiKit.Box(root, Vector2.zero, root.sizeDelta, color, UiKit.Ring).rectTransform;
            var label = UiKit.Title(root, word, 36, Vector2.zero, new Vector2(300, 60));
            label.color = color;
            var group = root.gameObject.AddComponent<CanvasGroup>();
            UiMotion.Run(this, 0.35f, t =>
            {
                ring.localScale = Vector3.one * Mathf.Lerp(1f, 1.5f, UiMotion.EaseOut(t));
                label.rectTransform.anchoredPosition = new Vector2(0, 40f * t);
                group.alpha = 1f - t * t;
            }, () => Destroy(root.gameObject));
        }

        // ---- ending -------------------------------------------------------------

        private void BeginEnd(string words, Color color)
        {
            ending = true;
            if (sim.Lost) hud.Flatline();
            center.text = words;
            center.color = color;
            alert.text = "";
            ball.gameObject.SetActive(false);
        }

        private void EndTick()
        {
            // The monitor keeps running while the screen fades out.
            var patient = sim.Vitals;
            hud.Tick(clock.Now, sim.Run.blood,
                $"Blood {patient.BloodVolumeMl:0} ml\nAnesthesia {patient.AnesthesiaPct:0}%");
            endingFor += Time.deltaTime;
            MusicFade = Mathf.Clamp01(1f - endingFor / EndPause);
            if (endingFor < EndPause) return;
            left = true;
            Finish();
        }

        private void Finish()
        {
            var lost = sim.Lost;
            var accuracy = lost ? 0 : sim.Run.Accuracy(chart.Notes.Count);
            var coins = lost ? 0 : DifficultyRules.Coins(file.difficulty, accuracy);
            var saved = SaveStore.Update(data =>
            {
                var record = data.GetOrCreate(file.caseId);
                record.attempts++;
                record.status = lost ? CaseStatus.PatientLost : CaseStatus.Completed;
                data.coins += coins;
                if (!lost) record.bestScore = Mathf.Max(record.bestScore, accuracy);
            });

            Flow.Result = new SurgeryResult
            {
                lost = lost, accuracy = accuracy, perfects = sim.Run.perfects, goods = sim.Run.goods,
                misses = sim.Run.misses, maxCombo = sim.Run.maxCombo, coins = coins, totalCoins = saved.coins
            };
            Flow.Go(GameState.PostOpShop);
        }

        public override void Cancel() => Flow.Go(GameState.CaseDrawer);

        private void OnDestroy() => lens?.Destroy();
    }
}
```

### Scripts/UI/SurgicalArmPivot.cs

```csharp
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
```

### Scripts/UI/ArtUi.cs

```csharp
using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>
    /// Places the cut-out art. "Source" points are pixels on the 1672 x 941 pictures, from the
    /// top left. "Stage" points are on the 1920 x 1080 canvas, from the centre.
    /// </summary>
    public static class ArtUi
    {
        public const float Scale = 1920f / GameArtSO.SourceWidth;

        public static RectTransform Stage(Transform parent)
        {
            var stage = UiKit.Node(parent, Vector2.zero, new Vector2(1920, 1080), "Stage");
            stage.gameObject.AddComponent<StageFit>();
            return stage;
        }

        public static Vector2 ToStage(float x, float y) =>
            new Vector2((x - GameArtSO.SourceWidth * 0.5f) * Scale, (GameArtSO.SourceHeight * 0.5f - y) * Scale);

        public static Vector2 ToSource(Vector2 stage) =>
            new Vector2(stage.x / Scale + GameArtSO.SourceWidth * 0.5f, GameArtSO.SourceHeight * 0.5f - stage.y / Scale);

        /// <summary>A whole source picture over the stage, at its own shape.</summary>
        public static Image Full(Transform stage, Sprite sprite)
        {
            var image = UiKit.Box(stage, Vector2.zero, new Vector2(1920, GameArtSO.SourceHeight * Scale), Color.white,
                sprite);
            image.preserveAspect = true;
            return image;
        }

        /// <summary>A cut-out at its own place. Pass the parent's source centre for a child of another piece.</summary>
        public static Image Piece(Transform parent, ArtPiece piece, Vector2? parentCentre = null)
        {
            var centre = piece.area.center;
            var position = ToStage(centre.x, centre.y);
            if (parentCentre.HasValue) position -= ToStage(parentCentre.Value.x, parentCentre.Value.y);
            return UiKit.Box(parent, position, piece.area.size * Scale, Color.white, piece.sprite);
        }

        /// <summary>
        /// A cut-out that can never be stretched: a slot at its place, which may be moved, with
        /// the picture fitted inside it at its own shape.
        /// </summary>
        public static Image Fitted(Transform parent, ArtPiece piece, out RectTransform slot)
        {
            var centre = piece.area.center;
            slot = UiKit.Node(parent, ToStage(centre.x, centre.y), piece.area.size * Scale, "Slot");
            var image = UiKit.Box(slot, Vector2.zero, Vector2.zero, Color.white, piece.sprite);
            image.preserveAspect = true;
            var fitter = image.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectRatio = piece.sprite.rect.width / piece.sprite.rect.height;
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            return image;
        }

        /// <summary>The pointer as a point inside a rect, measured from its pivot.</summary>
        public static Vector2 PointerIn(RectTransform rect)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rect, UnifiedInputAdapter.PointerPosition, null, out var local);
            return local;
        }

        public static bool Inside(Vector2[] polygon, Vector2 point)
        {
            var inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                var a = polygon[i];
                var b = polygon[j];
                if (a.y > point.y != b.y > point.y
                    && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }
    }
}
```

### Scripts/UI/UiKit.cs

```csharp
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>Cartoon UI built in code to match the pictures: soft fills with a thick dark outline.</summary>
    public static class UiKit
    {
        public static readonly Color32 Outline = new Color32(42, 16, 48, 255);
        public static readonly Color32 Pink = new Color32(242, 184, 224, 255);
        public static readonly Color32 Cream = new Color32(253, 240, 240, 255);
        public static readonly Color32 Grape = new Color32(126, 70, 172, 255);
        public static readonly Color32 Mint = new Color32(122, 214, 178, 255);
        public static readonly Color32 Gold = new Color32(255, 206, 84, 255);
        public static readonly Color32 Sky = new Color32(90, 205, 245, 255);
        public static readonly Color32 Red = new Color32(232, 64, 96, 255);
        public static readonly Color32 Ink = new Color32(46, 24, 60, 255);
        public static readonly Color32 Shade = new Color32(24, 8, 36, 190);

        private const int RoundSize = 64;
        private const int RoundRadius = 24;

        private static Font font;
        private static Sprite circle, ring, rounded, lamp;

        public static Sprite Circle => circle != null ? circle : circle = Disc(128, d => Mathf.Clamp01(64f - d));
        public static Sprite Ring => ring != null ? ring
            : ring = Disc(128, d => Mathf.Min(Mathf.Clamp01(64f - d), Mathf.Clamp01(d - 55f)));
        /// <summary>A light: full in the middle, fading to nothing at the rim.</summary>
        public static Sprite Lamp => lamp != null ? lamp
            : lamp = Disc(128, d => Mathf.Clamp01((64f - d) / 30f));
        public static Sprite Rounded => rounded != null ? rounded : rounded = MakeRounded();

        public static Color GradeColor(HitGrade grade) =>
            grade == HitGrade.Perfect ? (Color)Gold : grade == HitGrade.Good ? (Color)Sky : (Color)Red;

        /// <summary>Makes the object a full-screen canvas designed at 1920 x 1080.</summary>
        public static Canvas MakeCanvas(GameObject go, int order = 0)
        {
            var canvas = go.GetComponent<Canvas>();
            if (canvas == null) canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            if (go.GetComponent<GraphicRaycaster>() == null) go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform Node(Transform parent, Vector2 position, Vector2 size, string name = "Node")
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        /// <summary>A node that always fills its parent.</summary>
        public static RectTransform Fill(Transform parent, string name)
        {
            var rect = Node(parent, Vector2.zero, Vector2.zero, name);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            return rect;
        }

        public static Image Box(Transform parent, Vector2 position, Vector2 size, Color color, Sprite sprite = null)
        {
            var image = Node(parent, position, size, "Box").gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Image Sliced(Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var image = Box(parent, position, size, color, Rounded);
            image.type = Image.Type.Sliced;
            return image;
        }

        /// <summary>A rounded panel with a dark outline. Returns the inner fill.</summary>
        public static Image Card(Transform parent, Vector2 position, Vector2 size, Color fill)
        {
            var edge = Sliced(parent, position, size, Outline);
            return Sliced(edge.transform, Vector2.zero, size - new Vector2(12, 12), fill);
        }

        public static Text Label(Transform parent, string text, int size, Vector2 position, Vector2 area)
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var label = Node(parent, position, area, "Text").gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.fontStyle = FontStyle.Bold;
            label.text = text;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>Text with a dark edge, readable over any picture.</summary>
        public static Text Title(Transform parent, string text, int size, Vector2 position, Vector2 area)
        {
            var label = Label(parent, text, size, position, area);
            var edge = label.gameObject.AddComponent<Outline>();
            edge.effectColor = Outline;
            edge.effectDistance = new Vector2(3, -3);
            return label;
        }

        public static Button Button(Transform parent, string text, Vector2 position, Vector2 size, Color color, Action onClick)
        {
            EnsureEventSystem();
            var fill = Card(parent, position, size, color);
            var edge = fill.transform.parent.GetComponent<Image>();
            edge.raycastTarget = true;
            var button = edge.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                // Without this, Enter would press the last clicked button again.
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                onClick();
            });
            Label(fill.transform, text, 32, Vector2.zero, size).color = Ink;
            return button;
        }

        public static Slider Slider(Transform parent, Vector2 position, float width, float min, float max, float value,
            Action<float> onChange)
        {
            EnsureEventSystem();
            var root = Node(parent, position, new Vector2(width, 44), "Slider");
            var back = Card(root, Vector2.zero, new Vector2(width, 30), Grape);
            back.transform.parent.GetComponent<Image>().raycastTarget = true;

            var fillArea = Node(root, Vector2.zero, new Vector2(width - 20, 14), "FillArea");
            var fill = Box(fillArea, Vector2.zero, Vector2.zero, Gold);
            var handleArea = Node(root, Vector2.zero, new Vector2(width - 30, 44), "HandleArea");
            var handle = Box(handleArea, Vector2.zero, new Vector2(44, 0), Cream, Circle);
            handle.raycastTarget = true;

            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            fill.rectTransform.sizeDelta = Vector2.zero;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v => onChange(v));
            return slider;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private static Sprite Disc(int size, Func<float, float> alphaAtDistance)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            var centre = new Vector2(size * 0.5f, size * 0.5f);
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), centre);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alphaAtDistance(distance)) * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite MakeRounded()
        {
            var texture = new Texture2D(RoundSize, RoundSize, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[RoundSize * RoundSize];
            for (var y = 0; y < RoundSize; y++)
            for (var x = 0; x < RoundSize; x++)
            {
                var px = x + 0.5f;
                var py = y + 0.5f;
                var corner = new Vector2(
                    Mathf.Clamp(px, RoundRadius, RoundSize - RoundRadius),
                    Mathf.Clamp(py, RoundRadius, RoundSize - RoundRadius));
                var alpha = Mathf.Clamp01(RoundRadius - Vector2.Distance(new Vector2(px, py), corner) + 0.5f);
                pixels[y * RoundSize + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            var border = new Vector4(RoundRadius + 2, RoundRadius + 2, RoundRadius + 2, RoundRadius + 2);
            return Sprite.Create(texture, new Rect(0, 0, RoundSize, RoundSize), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, border);
        }
    }
}
```

### Scripts/Audio/CueSynth.cs

```csharp
using System;
using UnityEngine;
using Random = System.Random;

namespace Potter
{
    /// <summary>Short sounds made in code. The songs are real files; only the effects are made here.</summary>
    public static class CueSynth
    {
        private const int SampleRate = 44100;

        private static AudioClip perfect, good, miss, incision, clamp, zip, buy, hurt;

        public static AudioClip Perfect => perfect != null ? perfect : perfect = Make("CuePerfect", 0.14, s =>
        {
            Tone(s, 0.0, 0.14, 1320, 1320, 0.45f);
            Tone(s, 0.0, 0.09, 1980, 1980, 0.25f);
        });

        public static AudioClip Good => good != null ? good : good = Make("CueGood", 0.12,
            s => Tone(s, 0.0, 0.12, 880, 880, 0.55f));

        public static AudioClip Miss => miss != null ? miss : miss = Make("CueMiss", 0.25, s =>
        {
            Tone(s, 0.0, 0.25, 180, 60, 0.6f);
            Hiss(s, 0.0, 0.08, 0.15f, 1);
        });

        /// <summary>A noisy slicing swipe.</summary>
        public static AudioClip Incision => incision != null ? incision : incision = Make("CueIncision", 0.26, s =>
        {
            var noise = new Random(2);
            var previous = 0f;
            for (var i = 0; i < s.Length; i++)
            {
                var t = (float)i / s.Length;
                var white = (float)(noise.NextDouble() * 2 - 1);
                // The difference between samples keeps the high, thin part of the noise.
                var edge = (white - previous) * 0.5f;
                previous = white;
                s[i] += (edge * (1f - t) + white * t * 0.3f) * Mathf.Sin(Mathf.PI * t) * 0.6f;
            }
            Tone(s, 0.0, 0.26, 2400, 900, 0.12f);
        });

        /// <summary>Two metallic clicks.</summary>
        public static AudioClip Clamp => clamp != null ? clamp : clamp = Make("CueClamp", 0.18, s =>
        {
            foreach (var at in new[] { 0.0, 0.09 })
            {
                Tone(s, at, 0.05, 2600, 2600, 0.3f);
                Tone(s, at, 0.04, 4100, 4100, 0.2f);
                Hiss(s, at, 0.012, 0.25f, 3);
            }
        });

        /// <summary>The metallic run of zipper teeth.</summary>
        public static AudioClip Zip => zip != null ? zip : zip = Make("CueZip", 0.22, s =>
        {
            for (var i = 0; i < 9; i++)
            {
                var at = i * 0.022;
                Tone(s, at, 0.018, 3000 + i * 180, 2600 + i * 180, 0.22f);
                Tone(s, at, 0.012, 5200 + i * 90, 5200 + i * 90, 0.12f);
                Hiss(s, at, 0.006, 0.2f, 10 + i);
            }
        });

        public static AudioClip Buy => buy != null ? buy : buy = Make("CueBuy", 0.24, s =>
        {
            Tone(s, 0.0, 0.1, 990, 990, 0.4f);
            Tone(s, 0.09, 0.15, 1480, 1480, 0.4f);
        });

        /// <summary>A short "ow": the voice drops in pitch.</summary>
        public static AudioClip Hurt => hurt != null ? hurt : hurt = Make("CueHurt", 0.28, s =>
        {
            Tone(s, 0.0, 0.28, 520, 210, 0.45f);
            Tone(s, 0.0, 0.24, 1040, 430, 0.2f);
            Tone(s, 0.0, 0.2, 1560, 660, 0.1f);
            Hiss(s, 0.0, 0.05, 0.2f, 7);
        });

        private static AudioClip Make(string name, double seconds, Action<float[]> fill)
        {
            var samples = new float[(int)(seconds * SampleRate)];
            fill(samples);
            for (var i = 0; i < samples.Length; i++) samples[i] = Mathf.Clamp(samples[i], -0.79f, 0.79f);
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static void Tone(float[] into, double at, double seconds, double fromHz, double toHz, float volume)
        {
            var start = (int)(at * SampleRate);
            var count = (int)(seconds * SampleRate);
            var phase = 0.0;
            for (var i = 0; i < count && start + i < into.Length; i++)
            {
                var t = (double)i / count;
                phase += 2 * Math.PI * (fromHz + (toHz - fromHz) * t) / SampleRate;
                var attack = Math.Min(1.0, i / 90.0); // about 2 ms, so the sound does not click
                into[start + i] += (float)(Math.Sin(phase) * (1 - t) * attack) * volume;
            }
        }

        private static void Hiss(float[] into, double at, double seconds, float volume, int seed)
        {
            var noise = new Random(seed);
            var start = (int)(at * SampleRate);
            var count = (int)(seconds * SampleRate);
            for (var i = 0; i < count && start + i < into.Length; i++)
                into[start + i] += (float)(noise.NextDouble() * 2 - 1) * (1f - (float)i / count) * volume;
        }
    }
}
```

### Scripts/Data/GameArtSO.cs

```csharp
using System;
using UnityEngine;

namespace Potter
{
    /// <summary>A cut-out sprite and where it sits on its 1672x941 source picture (top-left origin).</summary>
    [Serializable]
    public struct ArtPiece
    {
        public Sprite sprite;
        public Rect area;
    }

    [Serializable]
    public struct ArmFrame
    {
        /// <summary>Its pivot is the bottom centre of the sleeve.</summary>
        public Sprite sprite;
        /// <summary>Sprite pixels from the pivot to the hand's working point, y up.</summary>
        public Vector2 tip;
    }

    [Serializable]
    public struct PatientArt
    {
        public string caseId;
        public Sprite calm, pain;
    }

    /// <summary>Every picture the game uses. Built from Art/Source~ by the ArtBuilder menu.</summary>
    public sealed class GameArtSO : ScriptableObject
    {
        public const float SourceWidth = 1672f;
        public const float SourceHeight = 941f;

        [Header("Title")]
        [Tooltip("The title picture with the heart removed.")]
        public Sprite titleBackground;
        [Tooltip("The heart without the zip pull.")]
        public ArtPiece heart;
        public ArtPiece zipPull;
        [Tooltip("The part of the game name that overlaps the heart.")]
        public ArtPiece titleOverlay;

        [Tooltip("The white sign on the power button, drawn again over its light.")]
        public ArtPiece powerIcon;
        public ArtPiece gearIcon;
        public ArtPiece speakerIcon;

        [Header("Case drawer")]
        public Sprite drawerBackground;
        [Tooltip("Each folder lifted. 0 green, 1 blue, 2 purple, 3 pink: back to front.")]
        public ArtPiece[] folders;
        [Tooltip("The folders pushed down in front of each lifted one. Empty for the pink folder.")]
        public ArtPiece[] folderFronts;
        public ArtPiece drawerFront;

        [Header("Folder in hand")]
        public Sprite tileBackground;
        [Tooltip("Same colour order, full 1672x941 pictures with the background removed.")]
        public Sprite[] hands;

        [Header("Surgery")]
        public Sprite surgeryBackground;
        public ArtPiece heartOrgan;
        public ArtPiece[] lungs;
        [Tooltip("2 x 2: row 0 open, row 1 pinch; column 0 left arm, column 1 right arm.")]
        public ArmFrame[] surgeryHands;
        [Tooltip("A strip of sleeve, stretched from the shoulder up to the arm's pivot.")]
        public Sprite sleeve;

        [Header("Patients")]
        public PatientArt[] patients;

        /// <summary>A patient's face, or null if the case has none.</summary>
        public Sprite Portrait(string caseId, bool pain)
        {
            foreach (var patient in patients)
                if (patient.caseId == caseId) return pain ? patient.pain : patient.calm;
            return null;
        }

        public static GameArtSO Load() => Resources.Load<GameArtSO>("GameArt");
    }
}
```

### Scripts/Data/CaseFileSO.cs

```csharp
using UnityEngine;

namespace Potter
{
    /// <summary>Authoring data for one surgery case. Runtime progress lives in CaseSaveData, not here.</summary>
    [CreateAssetMenu(fileName = "Case_", menuName = "Potter/Case File")]
    public sealed class CaseFileSO : ScriptableObject
    {
        [Tooltip("Stable save key. Do not change after players have saves.")]
        public string caseId;
        public string patientName;
        [TextArea] public string condition;
        public int age = 30;
        [Tooltip("The operation, shown on the patient profile.")]
        public string procedure;
        [Tooltip("1 Easy, 2 Medium, 3 Hard. It picks the song and the hit window.")]
        [Range(1, 3)] public int difficulty = 1;

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(caseId)) caseId = name;
        }
    }
}
```

### Scripts/Editor/ArtBuilder.cs

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Potter.EditorTools
{
    /// <summary>
    /// Cuts the pictures in Art/Source~ into the sprites the game moves, and fills Resources/GameArt.
    /// All coordinates are source picture pixels, counted from the top-left corner.
    /// </summary>
    public static class ArtBuilder
    {
        private const string Root = "Assets/RhythmOfSurgery";
        private const string Source = Root + "/Art/Source~";
        private const string Output = Root + "/Art/Generated";
        private const string ArtPath = Root + "/Resources/GameArt.asset";

        private static readonly string[] Colours = { "green", "blue", "purple", "pink" };

        /// <summary>A picture with row 0 at the top.</summary>
        private sealed class Pic
        {
            public readonly int w, h;
            public readonly Color32[] p;

            public Pic(int w, int h)
            {
                this.w = w;
                this.h = h;
                p = new Color32[w * h];
            }

            public Color32 this[int x, int y]
            {
                get => p[y * w + x];
                set => p[y * w + x] = value;
            }

            public static Pic Load(string name)
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                texture.LoadImage(File.ReadAllBytes($"{Source}/{name}"));
                var pic = new Pic(texture.width, texture.height);
                var raw = texture.GetPixels32();
                for (var y = 0; y < pic.h; y++)
                    Array.Copy(raw, (pic.h - 1 - y) * pic.w, pic.p, y * pic.w, pic.w);
                UnityEngine.Object.DestroyImmediate(texture);
                return pic;
            }

            /// <summary>
            /// Some pictures came a pixel or two narrower. The edge is repeated to fill the gap;
            /// nothing is resized, so nothing is stretched.
            /// </summary>
            public Pic Widened(int width)
            {
                if (w >= width) return this;
                var wide = new Pic(width, h);
                for (var y = 0; y < h; y++)
                for (var x = 0; x < width; x++)
                    wide[x, y] = this[Mathf.Min(x, w - 1), y];
                return wide;
            }

            public void Save(string path)
            {
                var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var raw = new Color32[w * h];
                for (var y = 0; y < h; y++) Array.Copy(p, y * w, raw, (h - 1 - y) * w, w);
                texture.SetPixels32(raw);
                File.WriteAllBytes(path, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private struct Saved
        {
            public string path;
            public Vector2 pivot;
        }

        private static readonly List<Saved> saved = new List<Saved>();

        private static string Save(Pic pic, string name, Vector2? pivot = null)
        {
            var path = $"{Output}/{name}.png";
            pic.Save(path);
            saved.Add(new Saved { path = path, pivot = pivot ?? new Vector2(0.5f, 0.5f) });
            return path;
        }

        // ---------------------------------------------------------------- shapes

        private static Vector2[] Poly(params float[] xy)
        {
            var points = new Vector2[xy.Length / 2];
            for (var i = 0; i < points.Length; i++) points[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            return points;
        }

        private static bool Inside(Vector2[] poly, float x, float y)
        {
            var inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if (poly[i].y > y != poly[j].y > y
                    && x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }

        private static float EdgeDistance(Vector2[] poly, float x, float y)
        {
            var best = float.MaxValue;
            var p = new Vector2(x, y);
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                best = Mathf.Min(best, SegmentDistance(p, poly[j], poly[i]));
            return best;
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = ab.sqrMagnitude > 0 ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return (p - a - ab * t).magnitude;
        }

        /// <summary>The polygon, grown by the given number of pixels.</summary>
        private static bool[] Mask(int w, int h, Vector2[] poly, float grow)
        {
            var mask = new bool[w * h];
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var v in poly)
            {
                minX = Mathf.Min(minX, v.x);
                minY = Mathf.Min(minY, v.y);
                maxX = Mathf.Max(maxX, v.x);
                maxY = Mathf.Max(maxY, v.y);
            }

            for (var y = Mathf.Max(0, (int)(minY - grow) - 1); y <= Mathf.Min(h - 1, (int)(maxY + grow) + 1); y++)
            for (var x = Mathf.Max(0, (int)(minX - grow) - 1); x <= Mathf.Min(w - 1, (int)(maxX + grow) + 1); x++)
                mask[y * w + x] = Inside(poly, x + 0.5f, y + 0.5f)
                                  || grow > 0 && EdgeDistance(poly, x + 0.5f, y + 0.5f) <= grow;
            return mask;
        }

        private static RectInt Bounds(int w, int h, bool[] mask, int padding)
        {
            int minX = w, minY = h, maxX = -1, maxY = -1;
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                if (mask[y * w + x])
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }

            return new RectInt(minX - padding, minY - padding,
                maxX - minX + 1 + padding * 2, maxY - minY + 1 + padding * 2);
        }

        /// <summary>Cuts the masked pixels out of a picture.</summary>
        private static Pic Cut(Pic from, bool[] mask, RectInt area)
        {
            var cut = new Pic(area.width, area.height);
            for (var y = 0; y < area.height; y++)
            for (var x = 0; x < area.width; x++)
            {
                int sx = area.x + x, sy = area.y + y;
                if (sx < 0 || sy < 0 || sx >= from.w || sy >= from.h) continue;
                var c = from[sx, sy];
                cut[x, y] = mask[sy * from.w + sx] ? c : new Color32(c.r, c.g, c.b, 0);
            }
            return cut;
        }

        private static Rect ToRect(RectInt r) => new Rect(r.x, r.y, r.width, r.height);

        // ---------------------------------------------------------------- title

        private static void Title(Pic src, out string background, out string heart, out Rect heartArea,
            out string pull, out Rect pullArea, out string overlay, out Rect overlayArea)
        {
            var heartPoly = Poly(835, 357, 818, 338, 795, 315, 770, 302, 740, 296, 710, 296, 675, 302, 650, 317,
                627, 340, 614, 370, 609, 410, 614, 445, 627, 475, 650, 507, 685, 545, 725, 582, 770, 620, 810, 652,
                835, 671, 860, 654, 895, 625, 935, 590, 980, 547, 1010, 515, 1032, 485, 1047, 455, 1057, 425,
                1057, 395, 1047, 360, 1030, 335, 1005, 312, 975, 299, 940, 296, 910, 300, 885, 310, 860, 330, 842, 347);
            var pullPoly = Poly(810, 362, 820, 359, 852, 360, 862, 366, 859, 380, 852, 397, 850, 400, 849, 415,
                844, 424, 832, 425, 826, 420, 822, 412, 821, 400, 815, 390, 810, 372);
            var tailPoly = Poly(962, 270, 962, 287, 966, 300, 980, 309, 995, 314, 1015, 315, 1030, 309, 1042, 297,
                1055, 280, 1055, 270);

            int w = src.w, h = src.h;
            var heartMask = Mask(w, h, heartPoly, 4);
            var pullMask = Mask(w, h, pullPoly, 2);
            var tailMask = Mask(w, h, tailPoly, 0);

            // The letters of the game name, without the red heart or the screen behind them.
            var letters = new bool[w * h];
            for (var i = 0; i < letters.Length; i++)
            {
                if (!tailMask[i]) continue;
                var c = src.p[i];
                var red = c.r > 55 && c.r > c.g * 1.6f && c.r > c.b * 1.15f;
                var screen = c.r < 90 && c.g > 70 && c.g < 160 && c.b < 180;
                letters[i] = !red && !screen;
            }

            var body = new Pic(w, h);
            Array.Copy(src.p, body.p, src.p.Length);
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var i = y * w + x;
                if (!heartMask[i]) continue;

                if (pullMask[i])
                {
                    // Under the pull: the zipper track from lower down, red from beside it.
                    body[x, y] = x >= 821 && x <= 850 ? src[x, y + 75]
                        : x < 821 ? src[807, y] : src[866, y];
                }

                if (tailMask[i])
                {
                    var edge = EdgeDistance(heartPoly, x + 0.5f, y + 0.5f);
                    var inside = Inside(heartPoly, x + 0.5f, y + 0.5f);
                    body[x, y] = !inside || edge < 6f ? new Color32(78, 9, 30, 255) : src[985, 345];
                }
            }
            // Nothing may stick up out of the notch once the pull has moved down.
            for (var y = 0; y < 364; y++)
            for (var x = 806; x <= 866; x++)
            {
                if (!heartMask[y * w + x]) continue;
                if (!Inside(heartPoly, x + 0.5f, y + 0.5f)) body[x, y] = new Color32(78, 9, 30, 0);
                else if (pullMask[y * w + x])
                    body[x, y] = EdgeDistance(heartPoly, x + 0.5f, y + 0.5f) < 6f
                        ? new Color32(78, 9, 30, 255) : src[x, y + 75];
            }
            var heartBounds = Bounds(w, h, heartMask, 4);
            heart = Save(Cut(body, heartMask, heartBounds), "heart");
            heartArea = ToRect(heartBounds);

            var pullBounds = Bounds(w, h, pullMask, 3);
            pull = Save(Cut(src, pullMask, pullBounds), "zip_pull");
            pullArea = ToRect(pullBounds);

            var tailBounds = Bounds(w, h, letters, 3);
            overlay = Save(Cut(src, letters, tailBounds), "title_overlay");
            overlayArea = ToRect(tailBounds);

            // Paint the heart (and the shadow round it) out with the screen next to it.
            var hole = Mask(w, h, heartPoly, 9);
            var back = new Pic(w, h);
            Array.Copy(src.p, back.p, src.p.Length);
            // Row by row, fade from the screen colour left of the hole to the colour right of it.
            // That matches the edges exactly, which is all that ever shows when the heart tilts.
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                if (!hole[y * w + x]) continue;
                var end = x;
                while (end + 1 < w && hole[y * w + end + 1]) end++;
                // The top rows lie against the name banner, so they take the screen just below it.
                var row = Mathf.Max(y, 312);
                int from = x, to = end;
                while (hole[row * w + from]) from--;
                while (hole[row * w + to]) to++;
                var left = ScreenColour(src, from, row, -1);
                var right = ScreenColour(src, to, row, 1);
                for (var i = x; i <= end; i++)
                    if (!letters[y * w + i])
                        back[i, y] = Color.Lerp(left, right, (i - x + 0.5f) / (end - x + 1));
                x = end;
            }
            background = Save(back, "title_bg");
        }

        /// <summary>The monitor colour just outside the hole, stepping over the peach sparkles.</summary>
        private static Color ScreenColour(Pic src, int x, int y, int step)
        {
            var sum = Color.clear;
            var count = 0;
            for (var d = 2; d < 80 && count < 4; d++)
            {
                var c = src[Mathf.Clamp(x + d * step, 0, src.w - 1), y];
                if (c.r > 170) continue;
                sum += (Color)c;
                count++;
            }
            return count > 0 ? sum / count : (Color)src[x, y];
        }

        /// <summary>The three title buttons: the white power sign, the gear and the speaker.</summary>
        private static void TitleButtons(Pic src, ArtPiece[] pieces, string[] paths)
        {
            int w = src.w, h = src.h;
            var gear = Poly(1337,134, 1340,128, 1360,128, 1364,134, 1364,140, 1374,138, 1379,134, 1386,136, 1391,143,
                1391,149, 1385,155, 1386,160, 1395,161, 1399,165, 1399,180, 1395,187, 1386,188, 1384,194, 1390,198,
                1391,204, 1384,212, 1379,214, 1373,209, 1367,211, 1366,217, 1361,219, 1342,219, 1338,214, 1338,208,
                1330,206, 1324,211, 1319,211, 1312,203, 1312,198, 1317,193, 1314,187, 1308,186, 1304,181, 1304,166,
                1308,161, 1317,160, 1318,155, 1311,150, 1311,145, 1318,136, 1325,134, 1330,139, 1337,140);
            var speaker = Poly(1314,258, 1317,254, 1335,253, 1356,235, 1362,233, 1368,236, 1372,248, 1378,246,
                1383,238, 1388,238, 1394,243, 1400,254, 1404,268, 1402,284, 1396,294, 1388,300, 1382,300, 1378,295,
                1373,290, 1368,301, 1363,305, 1357,304, 1336,289, 1318,288, 1314,284);

            // The sign is whatever is near white on the red button.
            var sign = new RectInt(812, 708, 46, 51);
            var icon = new Pic(sign.width, sign.height);
            for (var y = 0; y < sign.height; y++)
            for (var x = 0; x < sign.width; x++)
            {
                var c = src[sign.x + x, sign.y + y];
                var white = Mathf.Clamp01((c.g - 70) / 150f);
                icon[x, y] = new Color32(255, 248, 246, (byte)(white * 255f));
            }
            paths[0] = Save(icon, "power_icon");
            pieces[0].area = ToRect(sign);

            var shapes = new[] { gear, speaker };
            var names = new[] { "gear_icon", "speaker_icon" };
            for (var i = 0; i < shapes.Length; i++)
            {
                var mask = Mask(w, h, shapes[i], 1f);
                var bounds = Bounds(w, h, mask, 4);
                paths[i + 1] = Save(Cut(src, mask, bounds), names[i]);
                pieces[i + 1].area = ToRect(bounds);
            }
        }

        // ---------------------------------------------------------------- drawer

        private static readonly float[] FrontShape =
        {
            424,700, 1250,700, 1250,725, 1300,728, 1304,745, 1277,860, 1270,865, 405,865, 398,860, 371,745,
            372,728, 424,725
        };

        /// <summary>
        /// The drawer front comes from the closed picture. Each lifted folder, and the folders
        /// pushed down in front of it, come from that folder's own picture.
        /// </summary>
        private static void Drawer(Pic rest, out string[] folders, out Rect[] areas, out string[] befores,
            out Rect[] beforeAreas, out string front, out Rect frontArea)
        {
            int w = rest.w, h = rest.h;
            folders = new string[Colours.Length];
            areas = new Rect[Colours.Length];
            befores = new string[Colours.Length];
            beforeAreas = new Rect[Colours.Length];
            for (var f = 0; f < Colours.Length; f++)
            {
                var picture = Pic.Load($"drawer_{Colours[f]}.png").Widened(w);
                var mask = Outlined(picture, DrawerShapes.Raised[f]);
                var bounds = Bounds(w, h, mask, 10);
                folders[f] = Save(Cut(picture, mask, bounds), "folder_" + Colours[f]);
                areas[f] = ToRect(bounds);

                if (f >= DrawerShapes.Front.Length) continue;
                var beforeMask = Outlined(picture, DrawerShapes.Front[f]);
                var beforeBounds = Bounds(w, h, beforeMask, 3);
                befores[f] = Save(Cut(picture, beforeMask, beforeBounds), "before_" + Colours[f]);
                beforeAreas[f] = ToRect(beforeBounds);
            }

            var frontMask = Outlined(rest, Poly(FrontShape));
            var frontBounds = Bounds(w, h, frontMask, 3);
            front = Save(Cut(rest, frontMask, frontBounds), "drawer_front");
            frontArea = ToRect(frontBounds);
        }

        /// <summary>
        /// The polygon plus the dark outline drawn just outside it, and nothing else from outside.
        /// So a moved piece takes its own outline with it and leaves no rim of what was behind.
        /// </summary>
        private static bool[] Outlined(Pic src, Vector2[] poly)
        {
            int w = src.w, h = src.h;
            var mask = Mask(w, h, poly, 0.5f);
            var wide = Mask(w, h, poly, 5.5f);
            var dark = new bool[w * h];
            for (var i = 0; i < dark.Length; i++)
                dark[i] = wide[i] && !mask[i] && src.p[i].r + src.p[i].g + src.p[i].b < 260;

            var result = (bool[])mask.Clone();
            for (var y = 1; y < h - 1; y++)
            for (var x = 1; x < w - 1; x++)
            {
                var i = y * w + x;
                if (wide[i] && (dark[i] || dark[i - 1] || dark[i + 1] || dark[i - w] || dark[i + w])) result[i] = true;
            }
            return result;
        }

        // ---------------------------------------------------------------- folder in hand

        private static readonly Color32 TileColour = new Color32(135, 77, 173, 255);
        private static readonly Color32 GridColour = new Color32(56, 38, 107, 255);

        /// <summary>True for the tile, the grid and the soft pixels between them.</summary>
        private static bool Backdrop(Color32 c)
        {
            var grid = new Vector3(GridColour.r, GridColour.g, GridColour.b);
            var line = new Vector3(TileColour.r, TileColour.g, TileColour.b) - grid;
            var at = new Vector3(c.r, c.g, c.b) - grid;
            var t = Mathf.Clamp01(Vector3.Dot(at, line) / line.sqrMagnitude);
            return (at - line * t).magnitude < 30f;
        }

        private static string Hand(string colour)
        {
            var pic = Pic.Load($"hand_{colour}.png");
            int w = pic.w, h = pic.h;
            var gone = new bool[w * h];
            var queue = new Queue<int>();

            void Visit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return;
                var i = y * w + x;
                if (gone[i] || !Backdrop(pic.p[i])) return;
                gone[i] = true;
                queue.Enqueue(i);
            }

            for (var x = 0; x < w; x++)
            {
                Visit(x, 0);
                Visit(x, h - 1);
            }
            for (var y = 0; y < h; y++)
            {
                Visit(0, y);
                Visit(w - 1, y);
            }
            while (queue.Count > 0)
            {
                var i = queue.Dequeue();
                int x = i % w, y = i / w;
                Visit(x + 1, y);
                Visit(x - 1, y);
                Visit(x, y + 1);
                Visit(x, y - 1);
            }

            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var i = y * w + x;
                var c = pic.p[i];
                if (gone[i])
                {
                    pic.p[i] = new Color32(12, 4, 15, 0);
                    continue;
                }
                var edge = x > 0 && gone[i - 1] || x < w - 1 && gone[i + 1]
                           || y > 0 && gone[i - w] || y < h - 1 && gone[i + w];
                if (edge) pic.p[i] = new Color32((byte)(c.r / 2), (byte)(c.g / 2), (byte)(c.b / 2), 190);
            }
            return Save(pic, "hand_" + colour);
        }

        private static string Tile()
        {
            var pic = new Pic(1672, 941);
            const float cellW = 180f, cellH = 160f, firstX = 130f, firstY = 98f, half = 3f;
            for (var y = 0; y < pic.h; y++)
            for (var x = 0; x < pic.w; x++)
            {
                var dx = Mathf.Abs(Mathf.Repeat(x - firstX + cellW / 2f, cellW) - cellW / 2f);
                var dy = Mathf.Abs(Mathf.Repeat(y - firstY + cellH / 2f, cellH) - cellH / 2f);
                var line = Mathf.Clamp01(half + 0.5f - Mathf.Min(dx, dy));
                pic[x, y] = Color32.Lerp(TileColour, GridColour, line);
            }
            return Save(pic, "tile");
        }

        // ---------------------------------------------------------------- surgery

        private static string Organ(Pic src, string name, float cx, float cy, float rx, float ry, float degrees,
            out Rect area)
        {
            var angle = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            var reach = Mathf.CeilToInt(Mathf.Max(rx, ry)) + 3;
            var bounds = new RectInt((int)cx - reach, (int)cy - reach, reach * 2, reach * 2);
            var cut = new Pic(bounds.width, bounds.height);
            for (var y = 0; y < bounds.height; y++)
            for (var x = 0; x < bounds.width; x++)
            {
                var c = src[bounds.x + x, bounds.y + y];
                var dx = bounds.x + x + 0.5f - cx;
                var up = cy - (bounds.y + y + 0.5f);
                var u = dx * cos + up * sin;
                var v = -dx * sin + up * cos;
                var q = Mathf.Sqrt(u * u / (rx * rx) + v * v / (ry * ry));
                var alpha = Mathf.Clamp01((1f - q) * Mathf.Min(rx, ry) / 3f);
                // The pale ribs lie in front of the organs and must not move with them.
                if (c.g > 185 && c.r > 225) alpha = 0f;
                cut[x, y] = new Color32(c.r, c.g, c.b, (byte)(alpha * 255f));
            }
            area = ToRect(bounds);
            return Save(cut, name);
        }

        // ---------------------------------------------------------------- surgery hands

        private struct Frame
        {
            public string path;
            public Vector2 tip;
        }

        /// <summary>Frames of the sheet, counted row by row: the open palm and the pinch.</summary>
        private const int OpenArm = 20, PinchArm = 15;

        /// <summary>
        /// The sheet has 3 rows of 10 right arms. The game uses a 2 x 2 set made from it:
        /// row 0 open, row 1 pinch; column 0 the mirrored left arm, column 1 the right arm.
        /// </summary>
        private static Frame[] Hands(out string sleevePath)
        {
            var sheet = Pic.Load("hand_sheet.png");
            int w = sheet.w, h = sheet.h;
            var label = new int[w * h];
            var parts = new List<List<int>>();
            var stack = new Stack<int>();
            for (var start = 0; start < label.Length; start++)
            {
                if (label[start] != 0 || sheet.p[start].a < 128) continue;
                var part = new List<int>();
                label[start] = parts.Count + 1;
                stack.Push(start);
                while (stack.Count > 0)
                {
                    var i = stack.Pop();
                    part.Add(i);
                    int x = i % w, y = i / w;
                    for (var oy = -1; oy <= 1; oy++)
                    for (var ox = -1; ox <= 1; ox++)
                    {
                        int nx = x + ox, ny = y + oy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        var n = ny * w + nx;
                        if (label[n] != 0 || sheet.p[n].a < 128) continue;
                        label[n] = label[start];
                        stack.Push(n);
                    }
                }
                parts.Add(part);
            }

            var arms = parts.FindAll(part => part.Count > 2000);
            if (arms.Count != 30) throw new InvalidOperationException($"Expected 30 arms, found {arms.Count}.");

            float CentreY(List<int> part)
            {
                long sum = 0;
                foreach (var i in part) sum += i / w;
                return (float)sum / part.Count;
            }

            float CentreX(List<int> part)
            {
                long sum = 0;
                foreach (var i in part) sum += i % w;
                return (float)sum / part.Count;
            }

            arms.Sort((a, b) => CentreY(a).CompareTo(CentreY(b)));
            for (var row = 0; row < 3; row++)
                arms.Sort(row * 10, 10, Comparer<List<int>>.Create((a, b) => CentreX(a).CompareTo(CentreX(b))));

            var frames = new Frame[4];
            sleevePath = null;
            var chosen = new[] { OpenArm, PinchArm };
            var names = new[] { "open", "pinch" };
            for (var row = 0; row < 2; row++)
            {
                var arm = arms[chosen[row]];
                var mask = new bool[w * h];
                foreach (var i in arm) mask[i] = true;
                var tight = Bounds(w, h, mask, 0);

                // Keep the soft pixels right next to the solid shape, and none of the glow.
                var soft = (bool[])mask.Clone();
                foreach (var i in arm)
                    foreach (var n in new[] { i - 1, i + 1, i - w, i + w })
                        if (n >= 0 && n < soft.Length && sheet.p[n].a > 60) soft[n] = true;

                var bounds = new RectInt(tight.x - 3, tight.y - 3, tight.width + 6, tight.height + 6);
                var cut = Cut(sheet, soft, bounds);
                for (var i = 0; i < cut.p.Length; i++)
                {
                    if (cut.p[i].a >= 240) cut.p[i].a = 255;
                    else if (!soft[(bounds.y + i / cut.w) * w + bounds.x + i % cut.w]) cut.p[i].a = 0;
                }

                var bottom = tight.yMax - 1;
                int left = w, right = 0;
                foreach (var i in arm)
                {
                    if (i / w < bottom - 5) continue;
                    left = Mathf.Min(left, i % w);
                    right = Mathf.Max(right, i % w);
                }
                var pivotX = (left + right + 1) * 0.5f;
                float pivotY = tight.yMax;

                double tipSum = 0;
                var tipCount = 0;
                foreach (var i in arm)
                {
                    if (i / w > tight.y + 22) continue;
                    tipSum += i % w + 0.5;
                    tipCount++;
                }
                var tipX = (float)(tipSum / tipCount) - pivotX;
                var tipY = pivotY - (tight.y + 14f);

                var pivot = new Vector2((pivotX - bounds.x) / bounds.width, (bounds.yMax - pivotY) / bounds.height);
                var mirrored = new Pic(cut.w, cut.h);
                for (var y = 0; y < cut.h; y++)
                for (var x = 0; x < cut.w; x++)
                    mirrored[x, y] = cut[cut.w - 1 - x, y];

                frames[row * 2] = new Frame
                {
                    path = Save(mirrored, $"hand_{names[row]}_left", new Vector2(1f - pivot.x, pivot.y)),
                    tip = new Vector2(-tipX, tipY)
                };
                frames[row * 2 + 1] = new Frame
                {
                    path = Save(cut, $"hand_{names[row]}_right", pivot),
                    tip = new Vector2(tipX, tipY)
                };

                if (row != 0) continue;
                var strip = new RectInt(left - 2, bottom - 11, right - left + 5, 8);
                sleevePath = Save(Cut(sheet, mask, strip), "sleeve");
            }
            return frames;
        }

        // ---------------------------------------------------------------- patient portraits

        private struct Patient
        {
            public string caseId;
            public Color32 back, skin, hair;
            public bool longHair, beard, grey;
        }

        /// <summary>One simple face for each case. Change these to change the patients.</summary>
        private static readonly Patient[] Patients =
        {
            new Patient { caseId = "Case_Appendix", back = new Color32(178, 224, 120, 255),
                skin = new Color32(247, 208, 186, 255), hair = new Color32(58, 32, 42, 255), longHair = true },
            new Patient { caseId = "CASE-001", back = new Color32(92, 200, 232, 255),
                skin = new Color32(222, 170, 136, 255), hair = new Color32(34, 26, 34, 255), beard = true },
            new Patient { caseId = "Case_Spleen", back = new Color32(186, 116, 240, 255),
                skin = new Color32(238, 190, 158, 255), hair = new Color32(110, 64, 42, 255) },
            new Patient { caseId = "Case_Cardiac", back = new Color32(246, 98, 170, 255),
                skin = new Color32(232, 188, 164, 255), hair = new Color32(196, 190, 206, 255), longHair = true,
                grey = true }
        };

        private static string Portrait(Patient who, bool pain)
        {
            var pic = new Pic(256, 256);
            var back = pain ? new Color32(214, 50, 70, 255) : who.back;
            for (var i = 0; i < pic.p.Length; i++) pic.p[i] = back;
            var gown = new Color32(206, 232, 236, 255);

            if (who.longHair) Paint(pic, Bar(128, 108, 128, 178, 74), who.hair);
            Paint(pic, Shape(36, 262, 68, 208, 188, 208, 220, 262), gown);
            Paint(pic, Bar(128, 170, 128, 204, 22), who.skin);
            Paint(pic, Disc(62, 130, 14), who.skin);
            Paint(pic, Disc(194, 130, 14), who.skin);
            Paint(pic, Bar(128, 112, 128, 134, 64), who.skin);
            // The hair over the forehead.
            Paint(pic, Shape(62, 112, 64, 74, 92, 48, 128, 40, 166, 48, 192, 74, 194, 112, 172, 86, 144, 78,
                112, 84, 84, 90), who.hair);
            if (who.beard) Paint(pic, Shape(80, 160, 100, 196, 128, 204, 156, 196, 176, 160, 154, 180, 128, 184,
                102, 180), who.hair, 4f);

            var dark = Line;
            if (pain)
            {
                // Screwed-up eyes, an open mouth and a drop of sweat.
                Paint(pic, Bar(86, 110, 108, 122, 3), dark, 1f);
                Paint(pic, Bar(108, 122, 86, 134, 3), dark, 1f);
                Paint(pic, Bar(170, 110, 148, 122, 3), dark, 1f);
                Paint(pic, Bar(148, 122, 170, 134, 3), dark, 1f);
                Paint(pic, Bar(116, 166, 140, 166, 14), new Color32(96, 20, 44, 255), 5f);
                Paint(pic, Disc(194, 92, 10), new Color32(150, 220, 250, 255), 4f);
            }
            else
            {
                Paint(pic, Bar(84, 120, 108, 120, 3), dark, 1f);
                Paint(pic, Bar(148, 120, 172, 120, 3), dark, 1f);
                Paint(pic, Bar(112, 162, 128, 170, 3), dark, 1f);
                Paint(pic, Bar(128, 170, 144, 162, 3), dark, 1f);
            }
            if (who.grey)
            {
                Paint(pic, Hoop(96, 122, 22, 2), dark, 1f);
                Paint(pic, Hoop(160, 122, 22, 2), dark, 1f);
                Paint(pic, Bar(118, 120, 138, 120, 2), dark, 1f);
            }
            return Save(pic, $"portrait_{who.caseId}_{(pain ? "pain" : "calm")}");
        }

        // ---------------------------------------------------------------- tool icons

        private static readonly Color32 Line = new Color32(30, 14, 40, 255);
        private static readonly Color32 Steel = new Color32(226, 219, 240, 255);
        private static readonly Color32 SteelDark = new Color32(176, 163, 205, 255);
        private static readonly Color32 Pink = new Color32(243, 98, 150, 255);
        private static readonly Color32 Teal = new Color32(96, 201, 198, 255);
        private static readonly Color32 Gold = new Color32(251, 196, 72, 255);

        /// <summary>Paints one shape with its outline. distance is negative inside the shape.</summary>
        private static void Paint(Pic pic, Func<Vector2, float> distance, Color32 fill, float outline = 7f)
        {
            for (var y = 0; y < pic.h; y++)
            for (var x = 0; x < pic.w; x++)
            {
                var d = distance(new Vector2(x + 0.5f, y + 0.5f));
                if (d > outline + 1f) continue;
                Over(pic, x, y, Line, Mathf.Clamp01(outline + 0.5f - d));
                Over(pic, x, y, fill, Mathf.Clamp01(0.5f - d));
            }
        }

        private static void Over(Pic pic, int x, int y, Color32 colour, float alpha)
        {
            if (alpha <= 0f) return;
            Color under = pic[x, y];
            var outAlpha = alpha + under.a * (1f - alpha);
            var mixed = ((Color)colour * alpha + under * under.a * (1f - alpha)) / outAlpha;
            mixed.a = outAlpha;
            pic[x, y] = mixed;
        }

        private static Func<Vector2, float> Bar(float ax, float ay, float bx, float by, float radius) =>
            p => SegmentDistance(p, new Vector2(ax, ay), new Vector2(bx, by)) - radius;

        private static Func<Vector2, float> Disc(float x, float y, float radius) =>
            p => Vector2.Distance(p, new Vector2(x, y)) - radius;

        private static Func<Vector2, float> Hoop(float x, float y, float radius, float thickness) =>
            p => Mathf.Abs(Vector2.Distance(p, new Vector2(x, y)) - radius) - thickness;

        private static Func<Vector2, float> Shape(params float[] xy)
        {
            var poly = Poly(xy);
            return p => Inside(poly, p.x, p.y) ? -EdgeDistance(poly, p.x, p.y) : EdgeDistance(poly, p.x, p.y);
        }

        private static string Icon(string name, Action<Pic> draw)
        {
            var pic = new Pic(256, 256);
            for (var i = 0; i < pic.p.Length; i++) pic.p[i] = new Color32(30, 14, 40, 0);
            draw(pic);
            return Save(pic, "icon_" + name);
        }

        private static Dictionary<string, string> Icons() => new Dictionary<string, string>
        {
            ["Forceps"] = Icon("forceps", pic =>
            {
                Paint(pic, Bar(118, 222, 82, 74, 11), Steel);
                Paint(pic, Bar(82, 74, 110, 28, 8), Steel);
                Paint(pic, Bar(138, 222, 174, 74, 11), Steel);
                Paint(pic, Bar(174, 74, 146, 28, 8), Steel);
                Paint(pic, Bar(116, 224, 140, 224, 17), SteelDark);
                Paint(pic, Bar(100, 140, 108, 172, 7), Pink, 5f);
                Paint(pic, Bar(156, 140, 148, 172, 7), Pink, 5f);
            }),
            ["Scissors"] = Icon("scissors", pic =>
            {
                Paint(pic, Bar(100, 166, 90, 186, 9), Steel);
                Paint(pic, Bar(156, 166, 166, 186, 9), Steel);
                Paint(pic, Hoop(78, 206, 28, 9), Pink);
                Paint(pic, Hoop(178, 206, 28, 9), Pink);
                Paint(pic, Shape(150, 22, 172, 24, 112, 166, 92, 160), Steel);
                Paint(pic, Shape(106, 22, 84, 24, 144, 166, 164, 160), SteelDark);
                Paint(pic, Disc(128, 112, 10), Gold, 5f);
            }),
            ["Hemostat"] = Icon("hemostat", pic =>
            {
                Paint(pic, Bar(118, 110, 116, 56, 7), Steel);
                Paint(pic, Bar(116, 56, 134, 24, 7), Steel);
                Paint(pic, Bar(138, 110, 136, 62, 7), Steel);
                Paint(pic, Bar(136, 62, 150, 36, 7), Steel);
                Paint(pic, Bar(118, 110, 164, 188, 9), SteelDark);
                Paint(pic, Bar(138, 110, 92, 188, 9), Steel);
                Paint(pic, Bar(110, 160, 146, 160, 6), Steel, 5f);
                Paint(pic, Hoop(80, 208, 24, 8), Gold);
                Paint(pic, Hoop(176, 208, 24, 8), Gold);
                Paint(pic, Disc(128, 126, 10), Pink, 5f);
            }),
            ["SuctionTip"] = Icon("suction_tip", pic =>
            {
                var hose = new[]
                {
                    new Vector2(172, 150), new Vector2(204, 178), new Vector2(208, 210), new Vector2(180, 230),
                    new Vector2(140, 226), new Vector2(104, 206), new Vector2(68, 208), new Vector2(38, 232)
                };
                Paint(pic, p =>
                {
                    var best = float.MaxValue;
                    for (var i = 1; i < hose.Length; i++)
                        best = Mathf.Min(best, SegmentDistance(p, hose[i - 1], hose[i]));
                    return best - 11f;
                }, Teal);
                Paint(pic, Bar(46, 34, 130, 112, 11), Steel);
                Paint(pic, Bar(30, 34, 50, 22, 8), SteelDark);
                Paint(pic, Bar(132, 114, 174, 152, 23), Pink);
                Paint(pic, Bar(140, 106, 122, 126, 7), Gold, 5f);
                Paint(pic, Bar(156, 124, 166, 133, 4), Steel, 4f);
            }),
            ["BoneSaw"] = Icon("bone_saw", pic =>
            {
                var teeth = new List<float> { 88, 122, 196, 26, 226, 34, 236, 62 };
                var from = new Vector2(236, 62);
                var to = new Vector2(128, 162);
                var outward = new Vector2(to.y - from.y, from.x - to.x).normalized;
                const int count = 8;
                for (var i = 0; i < count; i++)
                {
                    var a = Vector2.Lerp(from, to, (i + 0.5f) / count) + outward * 15f;
                    var b = Vector2.Lerp(from, to, (i + 1f) / count);
                    teeth.Add(a.x);
                    teeth.Add(a.y);
                    teeth.Add(b.x);
                    teeth.Add(b.y);
                }
                Paint(pic, Shape(teeth.ToArray()), Steel);
                Paint(pic, Bar(108, 126, 196, 46, 3), SteelDark, 0f);
                Paint(pic, Bar(108, 146, 50, 204, 25), Pink);
                Paint(pic, Disc(96, 158, 8), Gold, 5f);
                Paint(pic, Disc(62, 192, 8), Gold, 5f);
            })
        };

        // ---------------------------------------------------------------- import

        private static void Import()
        {
            AssetDatabase.Refresh();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var file in saved)
                {
                    var importer = (TextureImporter)AssetImporter.GetAtPath(file.path);
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.mipmapEnabled = false;
                    importer.alphaIsTransparency = true;
                    importer.maxTextureSize = 2048;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    var settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    settings.spriteAlignment = (int)SpriteAlignment.Custom;
                    settings.spritePivot = file.pivot;
                    importer.SetTextureSettings(settings);
                    importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        private static Sprite Load(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new InvalidOperationException("No sprite at " + path);
            return sprite;
        }

        [MenuItem("Potter/Build Art")]
        public static void Build()
        {
            saved.Clear();
            Directory.CreateDirectory(Output);

            Title(Pic.Load("title.png"), out var titleBg, out var heart, out var heartArea, out var pull,
                out var pullArea, out var overlay, out var overlayArea);
            var buttons = new ArtPiece[3];
            var buttonPaths = new string[3];
            TitleButtons(Pic.Load("title.png"), buttons, buttonPaths);
            Drawer(Pic.Load("drawer.png"), out var folders, out var folderAreas, out var befores,
                out var beforeAreas, out var front, out var frontArea);
            var drawerBg = Save(Pic.Load("drawer.png"), "drawer_bg");

            var hands = new string[Colours.Length];
            for (var i = 0; i < Colours.Length; i++) hands[i] = Hand(Colours[i]);
            var tile = Tile();

            var surgery = Pic.Load("surgery.png");
            var surgeryBg = Save(surgery, "surgery_bg");
            var lungs = new string[3];
            var lungAreas = new Rect[3];
            lungs[0] = Organ(surgery, "lung_upper_left", 732, 437, 66, 41, 22, out lungAreas[0]);
            lungs[1] = Organ(surgery, "lung_upper_right", 941, 427, 55, 40, 0, out lungAreas[1]);
            lungs[2] = Organ(surgery, "lung_lower_left", 745, 670, 71, 49, 28, out lungAreas[2]);
            var organ = Organ(surgery, "heart_organ", 953, 662, 76, 60, 25, out var organArea);

            var frames = Hands(out var sleeve);
            var icons = Icons();
            var calm = Array.ConvertAll(Patients, who => Portrait(who, false));
            var hurt = Array.ConvertAll(Patients, who => Portrait(who, true));

            Import();

            Directory.CreateDirectory(Path.GetDirectoryName(ArtPath));
            var art = AssetDatabase.LoadAssetAtPath<GameArtSO>(ArtPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<GameArtSO>();
                AssetDatabase.CreateAsset(art, ArtPath);
            }

            art.titleBackground = Load(titleBg);
            art.heart = new ArtPiece { sprite = Load(heart), area = heartArea };
            art.zipPull = new ArtPiece { sprite = Load(pull), area = pullArea };
            art.titleOverlay = new ArtPiece { sprite = Load(overlay), area = overlayArea };
            for (var i = 0; i < buttons.Length; i++) buttons[i].sprite = Load(buttonPaths[i]);
            art.powerIcon = buttons[0];
            art.gearIcon = buttons[1];
            art.speakerIcon = buttons[2];
            art.drawerBackground = Load(drawerBg);
            art.folders = new ArtPiece[folders.Length];
            for (var i = 0; i < folders.Length; i++)
                art.folders[i] = new ArtPiece { sprite = Load(folders[i]), area = folderAreas[i] };
            art.folderFronts = new ArtPiece[befores.Length];
            for (var i = 0; i < befores.Length; i++)
                if (befores[i] != null)
                    art.folderFronts[i] = new ArtPiece { sprite = Load(befores[i]), area = beforeAreas[i] };
            art.drawerFront = new ArtPiece { sprite = Load(front), area = frontArea };
            art.tileBackground = Load(tile);
            art.hands = Array.ConvertAll(hands, Load);
            art.surgeryBackground = Load(surgeryBg);
            art.heartOrgan = new ArtPiece { sprite = Load(organ), area = organArea };
            art.lungs = new ArtPiece[lungs.Length];
            for (var i = 0; i < lungs.Length; i++)
                art.lungs[i] = new ArtPiece { sprite = Load(lungs[i]), area = lungAreas[i] };
            art.surgeryHands = new ArmFrame[frames.Length];
            for (var i = 0; i < frames.Length; i++)
                art.surgeryHands[i] = new ArmFrame { sprite = Load(frames[i].path), tip = frames[i].tip };
            art.patients = new PatientArt[Patients.Length];
            for (var i = 0; i < Patients.Length; i++)
                art.patients[i] = new PatientArt { caseId = Patients[i].caseId, calm = Load(calm[i]), pain = Load(hurt[i]) };
            art.sleeve = Load(sleeve);
            EditorUtility.SetDirty(art);

            foreach (var icon in icons)
            {
                var tool = AssetDatabase.LoadAssetAtPath<ToolSO>($"{Root}/Resources/Tools/Tool_{icon.Key}.asset");
                if (tool == null)
                {
                    Debug.LogWarning($"[Potter] No tool asset for icon {icon.Key}.");
                    continue;
                }
                tool.icon = Load(icon.Value);
                EditorUtility.SetDirty(tool);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Potter] Art built: {saved.Count} sprites.");
        }
    }
}
```
