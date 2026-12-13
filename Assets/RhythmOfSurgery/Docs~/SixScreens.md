# Rhythm of Surgery: six-screen build

## Script manifest

```json
{
  "asset_root": "Assets/RhythmOfSurgery",
  "unity_version": "6000.3.27f1",
  "git_action": "none",
  "scene": "Assets/RhythmOfSurgery/Scenes/Main.unity",
  "states": ["TitleHeart", "CaseDrawer", "FolderInHand", "ToolPrep", "SurgeryOsu", "PostOpShop"],
  "hit_windows_ms": { "Easy": 140, "Medium": 100, "Hard": 70, "perfect_share": 0.5 },
  "tool_loadout_cap": 5,
  "tools": ["forceps", "scissors", "hemostat", "suction_tip", "bone_saw"],
  "tracks": [
    { "difficulty": "Easy", "file": "Slow Pocket Funk.mp3", "bpm": 89.004, "first_beat_s": 0.796 },
    { "difficulty": "Medium", "file": "Pocket Funk Beat.mp3", "bpm": 110.001, "first_beat_s": 0.0775 },
    { "difficulty": "Hard", "file": "High-Speed Funk.mp3", "bpm": 144.999, "first_beat_s": 0.4995 }
  ],
  "scripts": [
    { "file": "Scripts/Game/GameFlow.cs", "spec": "Six states, one canvas, music, Esc/Enter/number keys" },
    { "file": "Scripts/UI/ScreenBase.cs", "spec": "Base class of every screen" },
    { "file": "Scripts/UI/TitleHeartController.cs", "spec": "SmoothDamp 0.15 s, +-6 deg hover, zip pull 18 px, click or drag to unzip, exit glow #FF2A2A" },
    { "file": "Scripts/UI/SettingsPanel.cs", "spec": "Master, BGM, SFX and hit timing sliders, full screen" },
    { "file": "Scripts/UI/CaseDrawerAnimator.cs", "spec": "EaseOutCubic 0.18 s, +42 px lift, 3 px white outline, song and difficulty card" },
    { "file": "Scripts/UI/FolderInHandController.cs", "spec": "0.25 s, 320 px slide in, tilt 0 to -4 deg, 12 px click wobble, patient page" },
    { "file": "Scripts/UI/ToolShopController.cs", "spec": "ToolPrep and PostOpShop: five tools, buy and carry" },
    { "file": "Scripts/UI/OsuSurgeryClock.cs", "spec": "AudioSettings.dspTime circles at random places, organ pulse on BPM, shake, blood" },
    { "file": "Scripts/UI/SurgicalArmPivot.cs", "spec": "Fixed shoulder, sleeve stretches so the hand stays on the mouse" },
    { "file": "Scripts/UI/ArtUi.cs", "spec": "Places the cut-out art" },
    { "file": "Scripts/UI/StageFit.cs", "spec": "Scales the pictures to cover the screen" },
    { "file": "Scripts/UI/UiKit.cs", "spec": "Buttons, cards and sliders in the art's style" },
    { "file": "Resources/UIOutline.shader", "spec": "Folder outline" },
    { "file": "Scripts/Gameplay/Surgery/SurgeryChart.cs", "spec": "Notes on the song's beat grid, random viewport places" },
    { "file": "Scripts/Gameplay/Surgery/SurgeryRules.cs", "spec": "Hit windows and coin rewards" },
    { "file": "Scripts/Gameplay/Surgery/SurgerySim.cs", "spec": "Judging, blood, organ event" },
    { "file": "Scripts/Editor/ArtBuilder.cs", "spec": "Menu Potter/Build Art" },
    { "file": "Scripts/Editor/TrackAnalyzer.cs", "spec": "Menu Potter/Analyze Tracks" }
  ],
  "verification": {
    "compile_errors": 0,
    "missing_scripts": 0,
    "play_test_errors_last_run": 0,
    "beat_grid_error_ms": 0.0,
    "tested_with_physical_mouse": false,
    "sound_checked_by_ear": false
  }
}
```

## Play Mode checklist

Open `Scenes/Main.unity` and press Play.

1. **Hover.** Move over the heart: it leans 6 degrees each way. On the zipper the pull drops and clicks. On the power button a red glow appears. In the drawer each folder lifts and gets a white edge.
2. **Click wobble.** Take a folder out, then click on it: the hands shake once, about 12 px. Move across the folder: it tilts up to -4 degrees.
3. **Arm pivot.** Start a surgery and move the mouse to all four corners: the hand stays on the mouse and the shoulder stays below the screen in one place.
4. **DSP beat sync.** Listen with your own speakers or headphones. Click when the ring touches the circle. The number under the circles shows how early or late you were. If most hits are late, raise Settings > Hit timing.
5. **Full loop.** Finish a surgery, buy a tool, press Enter for the next patient, Esc back to the title, then Exit.

## MonoBehaviour files

### Scripts/Game/GameFlow.cs

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace Potter
{
    /// <summary>The six screens of the game. There are no others.</summary>
    public enum GameState { TitleHeart, CaseDrawer, FolderInHand, ToolPrep, SurgeryOsu, PostOpShop }

    public struct SurgeryResult
    {
        public bool lost;
        public int accuracy, perfects, goods, misses, maxCombo;
        public int coins, totalCoins;
    }

    /// <summary>Owns the canvas and the music, and swaps one screen for the next.</summary>
    public sealed class GameFlow : MonoBehaviour
    {
        private const float FadeSeconds = 0.18f;

        [SerializeField] private CaseCatalogSO catalog;

        public GameState State { get; private set; }
        public ScreenBase Screen { get; private set; }
        public AudioSource Music { get; private set; }
        public IReadOnlyList<CaseFileSO> Cases => catalog.Cases;
        /// <summary>Also the folder colour: 0 green, 1 blue, 2 purple, 3 pink.</summary>
        public int SelectedIndex { get; set; }
        public CaseFileSO SelectedCase => Cases[SelectedIndex];
        public SurgeryResult Result { get; set; }

        private void Start()
        {
            UiKit.MakeCanvas(gameObject);
            UiKit.EnsureEventSystem();
            Music = gameObject.AddComponent<AudioSource>();
            Music.playOnAwake = false;
            GameSettings.ApplyMaster();
            Go(GameState.TitleHeart);
        }

        private void Update()
        {
            if (Music == null || Screen == null) return;
            // Read every frame so the sliders are heard at once. A screen may fade the music out.
            Music.volume = GameSettings.MusicVolume / 100f * Screen.MusicFade;

            if (UnifiedInputAdapter.CancelPressed) Screen.Cancel();
            else if (UnifiedInputAdapter.ConfirmPressed) Screen.Confirm();
            else if (UnifiedInputAdapter.NumberPressed >= 1) Screen.Number(UnifiedInputAdapter.NumberPressed);
        }

        public void Go(GameState next)
        {
            if (Screen != null)
            {
                Screen.gameObject.SetActive(false);
                Destroy(Screen.gameObject);
            }

            State = next;
            var root = UiKit.Fill(transform, next.ToString());
            var group = root.gameObject.AddComponent<CanvasGroup>();
            Screen = Create(root.gameObject, next);
            if (next != GameState.SurgeryOsu) PlayMenuMusic();
            Screen.Init(this);

            group.alpha = 0f;
            UiMotion.Run(this, FadeSeconds, t =>
            {
                if (group != null) group.alpha = t;
            });
        }

        private static ScreenBase Create(GameObject go, GameState state)
        {
            switch (state)
            {
                case GameState.CaseDrawer: return go.AddComponent<CaseDrawerAnimator>();
                case GameState.FolderInHand: return go.AddComponent<FolderInHandController>();
                case GameState.ToolPrep:
                case GameState.PostOpShop: return go.AddComponent<ToolShopController>();
                case GameState.SurgeryOsu: return go.AddComponent<OsuSurgeryClock>();
                default: return go.AddComponent<TitleHeartController>();
            }
        }

        /// <summary>The easy song loops behind the menus.</summary>
        private void PlayMenuMusic()
        {
            var tracks = TrackListSO.Load();
            if (tracks == null || tracks.tracks.Length == 0) return;
            var clip = tracks.tracks[0].clip;
            if (Music.isPlaying && Music.clip == clip && Music.loop) return;
            Music.Stop();
            Music.clip = clip;
            Music.loop = true;
            Music.time = 0f;
            Music.Play();
        }
    }
}
```

### Scripts/UI/ScreenBase.cs

```csharp
using UnityEngine;

namespace Potter
{
    /// <summary>One of the six screens. It builds its own UI when the flow shows it.</summary>
    public abstract class ScreenBase : MonoBehaviour
    {
        protected GameFlow Flow { get; private set; }
        protected GameArtSO Art { get; private set; }

        /// <summary>1 is full music volume.</summary>
        public float MusicFade { get; protected set; } = 1f;

        public void Init(GameFlow flow)
        {
            Flow = flow;
            Art = GameArtSO.Load();
            Build();
        }

        protected abstract void Build();

        /// <summary>Esc.</summary>
        public virtual void Cancel() { }

        /// <summary>Enter.</summary>
        public virtual void Confirm() { }

        /// <summary>Number keys 1-9.</summary>
        public virtual void Number(int key) { }
    }
}
```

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
        private Image exitGlow, gearGlow, speakerGlow;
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
        public float ExitGlowAlpha => exitGlow.color.a;

        protected override void Build()
        {
            stage = ArtUi.Stage(transform);
            ArtUi.Full(stage, Art.titleBackground);

            var glowColor = (Color)ExitGlow;
            glowColor.a = 0f;
            exitGlow = UiKit.Box(stage, ArtUi.ToStage(ExitSpot.x, ExitSpot.y), Vector2.one * 250f, glowColor, UiKit.Glow);
            gearGlow = UiKit.Box(stage, ArtUi.ToStage(GearSpot.x, GearSpot.y), Vector2.one * 190f, Color.clear, UiKit.Glow);
            speakerGlow = UiKit.Box(stage, ArtUi.ToStage(SpeakerSpot.x, SpeakerSpot.y), Vector2.one * 190f, Color.clear, UiKit.Glow);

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

            Fade(exitGlow, ExitGlow, overExit ? 1f : 0f);
            Fade(gearGlow, Color.white, overGear ? 0.9f : 0f);
            Fade(speakerGlow, Color.white, overSpeaker ? 0.9f : 0f);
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
```

### Scripts/UI/FolderInHandController.cs

```csharp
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
```

### Scripts/UI/ToolShopController.cs

```csharp
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>
    /// ToolPrep and PostOpShop: the five tools, to buy and to carry. After surgery it shows the
    /// result on top.
    /// </summary>
    public sealed class ToolShopController : ScreenBase
    {
        private IReadOnlyList<ToolSO> tools;
        private readonly List<Image> slotIcons = new List<Image>();
        private readonly List<Text> slotNames = new List<Text>();
        private readonly List<Text> states = new List<Text>();
        private readonly List<Image> cards = new List<Image>();
        private Text coins, message;
        private bool after;

        protected override void Build()
        {
            after = Flow.State == GameState.PostOpShop;
            tools = ToolCatalogSO.Load().Tools;

            var stage = ArtUi.Stage(transform);
            ArtUi.Full(stage, Art.tileBackground);
            var panel = UiKit.Card(transform, Vector2.zero, new Vector2(1740, 1000), UiKit.Pink).transform;

            Heading(panel);
            coins = UiKit.Title(panel, "", 36, new Vector2(620, 440), new Vector2(380, 60));
            coins.color = UiKit.Gold;

            UiKit.Label(panel, "CARRIED TOOLS  (keys 1-5 in surgery)", 26, new Vector2(0, 232), new Vector2(900, 36))
                .color = UiKit.Ink;
            for (var i = 0; i < Inventory.MaxLoadout; i++)
            {
                var slot = UiKit.Card(panel, new Vector2((i - 2) * 250, 140), new Vector2(230, 140), UiKit.Cream).transform;
                slotIcons.Add(UiKit.Box(slot, new Vector2(10, 14), new Vector2(92, 92), Color.white));
                slotNames.Add(UiKit.Label(slot, "", 22, new Vector2(0, -46), new Vector2(214, 30)));
                slotNames[i].color = UiKit.Ink;
                UiKit.Label(slot, (i + 1).ToString(), 34, new Vector2(-84, 40), new Vector2(40, 44)).color = UiKit.Grape;
            }

            for (var i = 0; i < tools.Count && i < Inventory.MaxLoadout; i++) ToolCard(panel, i);

            message = UiKit.Label(panel, "", 28, new Vector2(0, -350), new Vector2(1500, 40));
            message.color = UiKit.Red;

            if (after)
            {
                UiKit.Button(panel, "Title", new Vector2(-320, -425), new Vector2(360, 90), UiKit.Cream,
                    () => Flow.Go(GameState.TitleHeart));
                UiKit.Button(panel, "Next Patient  (Enter)", new Vector2(220, -425), new Vector2(520, 90), UiKit.Mint, Confirm);
            }
            else
            {
                UiKit.Button(panel, "Back  (Esc)", new Vector2(-320, -425), new Vector2(360, 90), UiKit.Cream, Cancel);
                UiKit.Button(panel, "Start Surgery  (Enter)", new Vector2(220, -425), new Vector2(520, 90), UiKit.Mint, Confirm);
            }

            Refresh(SaveStore.Update(data => Inventory.Normalize(data, tools)));
        }

        private void Heading(Transform panel)
        {
            var file = Flow.SelectedCase;
            var result = Flow.Result;
            var title = !after ? "PREPARE TOOLS" : result.lost ? "PATIENT LOST" : "OPERATION COMPLETE";
            var line = !after
                ? $"{file.patientName}  -  {file.condition}  -  {DifficultyRules.Name(file.difficulty)}"
                : $"Accuracy {result.accuracy}%      Perfect {result.perfects}   Good {result.goods}   Miss {result.misses}" +
                  $"      Best combo {result.maxCombo}x      Earned {result.coins} coins";

            var head = UiKit.Title(panel, title, 64, new Vector2(0, 420), new Vector2(1100, 80));
            if (after && result.lost) head.color = UiKit.Red;
            UiKit.Label(panel, line, 30, new Vector2(0, 330), new Vector2(1600, 44)).color = UiKit.Ink;
        }

        private void ToolCard(Transform panel, int index)
        {
            var tool = tools[index];
            var fill = UiKit.Card(panel, new Vector2((index - 2) * 324, -130), new Vector2(304, 350), UiKit.Cream);
            var edge = fill.transform.parent.GetComponent<Image>();
            edge.raycastTarget = true;
            var button = edge.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => Choose(index));
            cards.Add(fill);

            var card = fill.transform;
            var icon = UiKit.Box(card, new Vector2(0, 100), new Vector2(120, 120), Color.white, tool.icon);
            icon.preserveAspect = true;
            icon.enabled = tool.icon != null;
            UiKit.Label(card, tool.displayName, 32, new Vector2(0, 20), new Vector2(280, 42)).color = UiKit.Ink;
            UiKit.Label(card, tool.description, 22, new Vector2(0, -50), new Vector2(264, 90)).color = UiKit.Grape;
            states.Add(UiKit.Label(card, "", 28, new Vector2(0, -135), new Vector2(280, 40)));
        }

        /// <summary>Buys the tool if it is not owned, otherwise puts it in or takes it out.</summary>
        public void Choose(int index)
        {
            if (index < 0 || index >= tools.Count) return;

            var tool = tools[index];
            var note = "";
            var bought = false;
            var data = SaveStore.Update(save =>
            {
                Inventory.Normalize(save, tools);
                if (!save.ownedTools.Contains(tool.toolId))
                {
                    bought = Inventory.TryBuy(save, tool);
                    if (!bought) note = $"Not enough coins for {tool.displayName}.";
                    else Inventory.TryToggle(save, tool);
                }
                else if (!Inventory.TryToggle(save, tool))
                {
                    note = $"You can carry {Inventory.MaxLoadout} tools. Take one out first.";
                }
            });

            if (bought) Sfx.Play(CueSynth.Buy);
            else Sfx.Play(CueSynth.Clamp);
            message.text = note;
            Refresh(data);
        }

        private void Refresh(CaseSaveData data)
        {
            coins.text = $"Coins {data.coins}";

            for (var i = 0; i < slotNames.Count; i++)
            {
                var tool = i < data.equippedTools.Count ? Find(data.equippedTools[i]) : null;
                slotNames[i].text = tool != null ? tool.displayName : "empty";
                slotIcons[i].sprite = tool != null ? tool.icon : null;
                slotIcons[i].enabled = tool != null && tool.icon != null;
                slotIcons[i].preserveAspect = true;
            }

            for (var i = 0; i < states.Count; i++)
            {
                var tool = tools[i];
                var equipped = data.equippedTools.Contains(tool.toolId);
                var owned = data.ownedTools.Contains(tool.toolId);
                states[i].text = equipped ? "CARRIED" : owned ? "carry" : $"BUY  {tool.price}";
                states[i].color = equipped ? new Color32(24, 140, 90, 255) : owned ? UiKit.Grape : UiKit.Red;
                cards[i].color = equipped ? new Color32(214, 250, 226, 255) : (Color)UiKit.Cream;
            }
        }

        private ToolSO Find(string toolId)
        {
            foreach (var tool in tools)
                if (tool.toolId == toolId) return tool;
            return null;
        }

        public override void Number(int key) => Choose(key - 1);

        public override void Confirm() => Flow.Go(after ? GameState.CaseDrawer : GameState.SurgeryOsu);

        public override void Cancel() => Flow.Go(after ? GameState.TitleHeart : GameState.FolderInHand);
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
        private const float BarWidth = 420f;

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
        private RectTransform world, decals, field, ball, bloodFill, heartOrgan;
        private RectTransform[] lungs;
        private SurgicalArmPivot arm;
        private CameraLens lens;
        private Text vitals, feedback, alert, progress, combo, center;
        private float shakeLeft, circleScale = 1f, endingFor;
        private bool ending, left;

        /// <summary>Set before the screen opens to get the same circle places again. Used by tests.</summary>
        public static int? NextSeed;

        public SurgerySim Sim => sim;
        public SurgeryChart Chart => chart;
        public SurgicalArmPivot Arm => arm;
        public double SongTime => clock.Now;
        public float ShakeLeft => shakeLeft;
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
            var left = Corner(new Vector2(0, 1), new Vector2(300, -90), new Vector2(560, 150));
            UiKit.Label(left, file.patientName, 36, new Vector2(0, 38), new Vector2(530, 44)).color = UiKit.Ink;
            UiKit.Label(left, file.condition, 22, new Vector2(0, -2), new Vector2(530, 32)).color = UiKit.Ink;
            UiKit.Label(left, $"{track.title}  -  {DifficultyRules.Name(file.difficulty)}", 22, new Vector2(0, -38),
                new Vector2(530, 30)).color = UiKit.Grape;

            var right = Corner(new Vector2(1, 1), new Vector2(-260, -90), new Vector2(480, 150));
            UiKit.Label(right, "BLOOD", 24, new Vector2(0, 48), new Vector2(440, 30)).color = UiKit.Ink;
            var back = UiKit.Box(right, new Vector2(0, 16), new Vector2(BarWidth, 24), UiKit.Outline);
            bloodFill = UiKit.Box(back.transform, Vector2.zero, new Vector2(BarWidth, 18), UiKit.Red).rectTransform;
            bloodFill.anchorMin = bloodFill.anchorMax = bloodFill.pivot = new Vector2(0, 0.5f);
            vitals = UiKit.Label(right, "", 22, new Vector2(0, -36), new Vector2(460, 60));
            vitals.color = UiKit.Ink;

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

        private Transform Corner(Vector2 anchor, Vector2 position, Vector2 size)
        {
            var fill = UiKit.Card(transform, Vector2.zero, size, new Color32(253, 240, 240, 225));
            var edge = (RectTransform)fill.transform.parent;
            edge.anchorMin = edge.anchorMax = anchor;
            edge.anchoredPosition = position;
            return fill.transform;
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
            if (UnifiedInputAdapter.HitPressed && PointerOver(sim.Run.nextNote, pointer)) sim.Press(judgeTime);
            if (sim.Holding)
                sim.Hold(judgeTime, UnifiedInputAdapter.HitHeld && PointerOnHold(sim.HeldIndex, pointer, now));
            sim.Tick(judgeTime);

            Refresh(now);
            arm.Follow(pointer, UnifiedInputAdapter.HitHeld);

            var last = chart.Notes.Count == 0 ? 0 : chart.Notes[chart.Notes.Count - 1].EndTime;
            if (sim.Lost) BeginEnd("PATIENT LOST", UiKit.Red);
            else if (sim.Finished && now > last + 0.8) BeginEnd("SURGERY DONE", UiKit.Mint);
        }

        // ---- rules on screen -------------------------------------------------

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
            vitals.text = $"Heart {patient.HeartRateBpm:0} bpm    Blood {patient.BloodVolumeMl:0} ml\n" +
                          $"Anesthesia {patient.AnesthesiaPct:0}%";
            bloodFill.sizeDelta = new Vector2(BarWidth * run.blood / 100f, 18);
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
            var reach = SurgeryFx.ShakeAmplitude * SurgeryFx.ShakePixelsPerUnit * (shakeLeft / SurgeryFx.ShakeSeconds);
            world.anchoredPosition = shakeLeft > 0f ? Random.insideUnitCircle * reach : Vector2.zero;

            // The organs kick on each beat of the song.
            var beats = (songTime - chart.FirstBeat) / chart.BeatSeconds;
            var kick = beats < 0 ? 0f : Mathf.Exp(-6f * (float)(beats - Math.Floor(beats)));
            // More than 6% and the upper lungs cover the ribs.
            heartOrgan.localScale = Vector3.one * (1f + 0.06f * kick);
            var breath = beats < 0 ? 0f : 0.5f - 0.5f * Mathf.Cos((float)(beats % 2.0) * Mathf.PI);
            foreach (var lung in lungs) lung.localScale = Vector3.one * (1f + 0.045f * breath);

            lens.Tick(delta);
        }

        private void Shake() => shakeLeft = SurgeryFx.ShakeSeconds;

        private void ShowOrganFailed()
        {
            feedback.text = $"ORGAN DAMAGED  -{SurgeryRules.OrganFailBloodLost:0}% blood";
            feedback.color = UiKit.Red;
            Shake();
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

            Sfx.Play(hit.grade == HitGrade.Perfect ? CueSynth.Perfect
                : hit.grade == HitGrade.Good ? CueSynth.Good : CueSynth.Miss);

            var note = circles[hit.noteIndex].note;
            var at = hit.grade == HitGrade.Miss ? new Vector2(note.x, note.y) : new Vector2(note.endX, note.endY);
            Burst(at, word, color);
            if (hit.grade != HitGrade.Miss) return;

            Shake();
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
            center.text = words;
            center.color = color;
            alert.text = "";
            ball.gameObject.SetActive(false);
        }

        private void EndTick()
        {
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
    /// The surgeon's arm. The shoulder never moves; the arm turns and the sleeve grows so the
    /// hand stays on the mouse.
    /// </summary>
    public sealed class SurgicalArmPivot : MonoBehaviour
    {
        /// <summary>Where the shoulder is, as a share of the screen. Below the bottom edge.</summary>
        public static readonly Vector2 ShoulderViewport = new Vector2(0.62f, -0.2f);
        /// <summary>The arm is a little see-through, so it never hides a circle.</summary>
        private const float ArmAlpha = 0.72f;
        private const float ArmScale = 1.5f;
        private const float MaxReach = 1900f;
        private const int OpenFrame = 24, GripFrame = 20;
        private const float GripSeconds = 0.08f;

        private RectTransform root, sleeve, hand, tool;
        private Image handImage, toolImage;
        private ArmFrame[] frames;
        private float grip;
        private int shown = -1;

        public Vector2 Shoulder => root.anchoredPosition;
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
            frames = art.armFrames;
            root = (RectTransform)transform;
            root.anchorMin = root.anchorMax = ShoulderViewport;
            root.anchoredPosition = Vector2.zero;

            var strip = UiKit.Box(root, Vector2.zero, Vector2.zero, Color.white, art.sleeve);
            sleeve = strip.rectTransform;
            sleeve.pivot = new Vector2(0.5f, 0f);
            if (art.sleeve != null) sleeve.sizeDelta = new Vector2(art.sleeve.rect.width * ArmScale, 0f);

            handImage = UiKit.Box(root, Vector2.zero, Vector2.zero, Color.white);
            hand = handImage.rectTransform;
            toolImage = UiKit.Box(root, Vector2.zero, new Vector2(110, 110), Color.white);
            toolImage.preserveAspect = true;
            toolImage.enabled = false;
            tool = toolImage.rectTransform;

            gameObject.AddComponent<CanvasGroup>().alpha = ArmAlpha;

            ShowFrame(OpenFrame);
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

        /// <summary>Puts the hand on a screen position. pressed closes it.</summary>
        public void Follow(Vector2 screenPosition, bool pressed)
        {
            grip = Mathf.MoveTowards(grip, pressed ? 1f : 0f, Time.deltaTime / GripSeconds);
            ShowFrame(Mathf.RoundToInt(Mathf.Lerp(OpenFrame, GripFrame, grip)));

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

### Scripts/UI/StageFit.cs

```csharp
using UnityEngine;

namespace Potter
{
    /// <summary>Scales a 1920 x 1080 picture stage so it covers the screen at any shape.</summary>
    public sealed class StageFit : MonoBehaviour
    {
        private void OnEnable() => Fit();
        private void Update() => Fit();

        private void Fit()
        {
            var parent = transform.parent as RectTransform;
            if (parent == null) return;
            var size = parent.rect.size;
            if (size.x <= 0f || size.y <= 0f) return;
            var scale = Mathf.Max(size.x / 1920f, size.y / 1080f);
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
```
