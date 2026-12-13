# Tool beats, intro comic and dossier patch

## JSON manifest

```json
{
  "editable_root": "Assets/RhythmOfSurgery",
  "git_action": "none",
  "unity_version": "6000.3.27f1",
  "state_flow": [
    "TitleHeart",
    "IntroCutscene",
    "CaseDrawer",
    "FolderInHand",
    "ToolPrep",
    "SurgeryOsu",
    "PostOpShop"
  ],
  "scripts": [
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Game/GameFlow.cs",
      "spec": "IntroCutscene state added; keys ignored while a tool key is being set"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/TitleHeartController.cs",
      "spec": "No Play button or prompt; unzip, then 0.65s EaseInQuad dive (magnify 1 to 6.25, same view as ortho 5.0 to 0.8)"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/ComicCutscenePlayer.cs",
      "spec": "New: 3 comic pages, a bubble every 2.0s with a 0.18s pop from 0.85; Skip button and Esc"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/FolderInHandController.cs",
      "spec": "Paper dossier: tilted clipped photo, #F2E6C9 sheets, #3A2E24 rules, #B22222 stamp, folder-tab buttons"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/OsuSurgeryClock.cs",
      "spec": "Mouse aims, Z/X/Space hit, tool keys pick, F uses tool power; circles show tool and key; wrong tool is BAD"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/ToolShopController.cs",
      "spec": "Shows tool keys and the BAD count"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/SettingsPanel.cs",
      "spec": "Tool key section"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/KeyRemapper.cs",
      "spec": "New: press-a-key remapping with swap, so no duplicates"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Persistence/ToolKeys.cs",
      "spec": "New: five tool keys in PlayerPrefs; doubled or bad values reset to 1-5"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Input/UnifiedInputAdapter.cs",
      "spec": "Keyboard taps; mouse holds only grab sliders and holds"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Gameplay/Surgery/SurgeryChart.cs",
      "spec": "Tool per run of circles: 8 easy, 6 medium, 4 hard"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Gameplay/Surgery/SurgerySim.cs",
      "spec": "BAD grade for the wrong tool on taps, sliders and holds"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Gameplay/Surgery/SurgeryRules.cs",
      "spec": "HitGrade.Bad costs 6% blood"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Gameplay/Surgery/SurgeryRun.cs",
      "spec": "BAD count"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Gameplay/ToolBelt.cs",
      "spec": "Forceps renamed to Scalpel"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Gameplay/Inventory.cs",
      "spec": "Old saves swap Forceps for Scalpel"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Data/GameArtSO.cs",
      "spec": "Comic pages and paper clip"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/UiKit.cs",
      "spec": "Orange for BAD"
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Editor/ArtBuilder.cs",
      "spec": "Cuts comic bubbles, 4 patient faces (calm and pain), scalpel icon, paper clip"
    }
  ],
  "assets": [
    {
      "file": "Assets/RhythmOfSurgery/Resources/Tools/Tool_Scalpel.asset",
      "spec": "Renamed from Tool_Forceps"
    },
    {
      "file": "Assets/RhythmOfSurgery/Art/Source~",
      "spec": "Added comic_1-3.png and portraits.png"
    },
    {
      "file": "Drawer sprites",
      "spec": "Already Uncompressed, 2048, no mipmaps, preserveAspect, +42px in 0.18s; checked again, unchanged"
    }
  ],
  "verification": {
    "method": "temporary Play Mode script at 1920x1080",
    "checks_passed": 28,
    "checks_failed": 0,
    "console_errors": 0
  },
  "verification_exit_code": 0
}
```

## C# scripts

### Game/GameFlow.cs

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace Potter
{
    /// <summary>The seven screens of the game. There are no others.</summary>
    public enum GameState { TitleHeart, IntroCutscene, CaseDrawer, FolderInHand, ToolPrep, SurgeryOsu, PostOpShop }

    public struct SurgeryResult
    {
        public bool lost;
        public int accuracy, perfects, goods, bads, misses, maxCombo;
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

            // While Settings waits for a new key, that key press belongs to Settings alone.
            if (ToolKeys.Busy) return;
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
                case GameState.IntroCutscene: return go.AddComponent<ComicCutscenePlayer>();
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

### UI/TitleHeartController.cs

```csharp
using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>The title: a zippered heart. Unzipping it is the only way in.</summary>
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
        /// <summary>The dive into the heart: an orthographic size going from 5.0 down to 0.8.</summary>
        public const float ZoomSeconds = 0.65f;
        public const float ZoomFromSize = 5f, ZoomToSize = 0.8f;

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
        /// <summary>How far the dive has magnified the picture: 1 before it, 6.25 at the end.</summary>
        public float Zoom => transform.localScale.x;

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

            muteText = UiKit.Title(stage, "", 26, ArtUi.ToStage(1358f, 322f), new Vector2(200, 36));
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

        /// <summary>Unzips the heart, dives into it, then starts the intro.</summary>
        public void Play()
        {
            if (leaving || SettingsOpen) return;
            leaving = true;
            dragging = false;
            Sfx.Play(CueSynth.Zip);
            var from = pullOffset;
            var to = (PullBottomY - PullTopY) * ArtUi.Scale;
            UiMotion.Run(this, UnzipSeconds, t => SetPull(Mathf.Lerp(from, to, UiMotion.EaseOut(t))),
                Dive);
        }

        /// <summary>
        /// The menu is drawn flat on the screen, so the camera's zoom is done by magnifying the
        /// picture about the heart: the same view as an orthographic size shrinking from 5 to 0.8.
        /// </summary>
        private void Dive()
        {
            var screen = (RectTransform)transform;
            var cavity = (Vector2)screen.InverseTransformPoint(heart.TransformPoint(Vector3.zero));
            var slit = opening.sizeDelta;
            UiMotion.Run(this, ZoomSeconds, t =>
            {
                var eased = t * t; // EaseInQuad
                var zoom = ZoomFromSize / Mathf.Lerp(ZoomFromSize, ZoomToSize, eased);
                screen.localScale = Vector3.one * zoom;
                // The heart slides to the middle of the screen as it grows.
                screen.anchoredPosition = -cavity * zoom * eased;
                // The slit gapes wide enough to swallow the view.
                opening.sizeDelta = Vector2.Lerp(slit, new Vector2(330f, slit.y * 1.3f), eased);
                opening.anchoredPosition = Vector2.Lerp(opening.anchoredPosition, Vector2.zero, eased);
                opening.SetAsLastSibling();
            }, () => Flow.Go(GameState.IntroCutscene));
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
    }
}
```

### UI/ComicCutscenePlayer.cs

```csharp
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
```

### UI/FolderInHandController.cs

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
            var window = Mathf.RoundToInt((float)(DifficultyRules.Window(file.difficulty) * 1000.0));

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
```

### UI/OsuSurgeryClock.cs

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Potter
{
    /// <summary>
    /// The surgery, played with both hands: the mouse aims, the keyboard picks the tool and taps
    /// the beat. Circles are timed against the song's AudioSettings.dspTime position. Nothing
    /// here counts frames to keep the beat.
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

        /// <summary>One colour for each tool, in tool-key order.</summary>
        private static readonly Color32[] ToolColors =
        {
            new Color32(56, 189, 248, 255), new Color32(45, 212, 191, 255), new Color32(251, 191, 36, 255),
            new Color32(167, 139, 250, 255), new Color32(244, 114, 182, 255)
        };

        private sealed class Circle
        {
            public RectTransform root, ring, fill;
            public CanvasGroup group, trackGroup;
            public SurgeryNote note;
        }

        private readonly List<Circle> circles = new List<Circle>();
        private readonly List<Image> toolBoxes = new List<Image>();
        private readonly List<Image> toolEdges = new List<Image>();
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
        private Text feedback, alert, progress, combo, center, controls;
        private int held;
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
        /// <summary>Mistakes shown so far: missed notes, wrong tools and taps that hit nothing.</summary>
        public int Hurts { get; private set; }
        public float HeartScale => heartOrgan.localScale.x;
        public RectTransform CircleRect(int i) => circles[i].root;
        /// <summary>The tool in the hand, as a tool-key slot: 0 Scalpel to 4 Bone Saw.</summary>
        public int HeldTool => held;
        public RectTransform ToolSlot(int i) => (RectTransform)toolEdges[i].transform;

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

        private static int ToolSlotOf(SurgeryNote note) => Mathf.Max(0, Array.IndexOf(ToolKeys.Ids, note.tool));

        private Circle MakeCircle(SurgeryNote note)
        {
            var slot = ToolSlotOf(note);
            var color = ToolColors[slot];

            var root = UiKit.Node(field, Vector2.zero, Vector2.one * CircleSize, "Circle");
            Pin(root, note.x, note.y);
            root.SetAsFirstSibling(); // the earlier circle is drawn on top
            UiKit.Box(root, Vector2.zero, root.sizeDelta, UiKit.Outline, UiKit.Circle);
            UiKit.Box(root, Vector2.zero, root.sizeDelta * 0.92f, Color.white, UiKit.Circle);
            UiKit.Box(root, Vector2.zero, root.sizeDelta * 0.82f, color, UiKit.Circle);
            UiKit.Box(root, Vector2.zero, root.sizeDelta * 0.62f, UiKit.Cream, UiKit.Circle);
            RectTransform fill = null;
            if (note.type == NoteType.ClampHold)
            {
                fill = UiKit.Box(root, Vector2.zero, root.sizeDelta * 0.82f, new Color32(255, 255, 255, 170),
                    UiKit.Circle).rectTransform;
                fill.localScale = Vector3.zero;
            }
            // The tool to hold, and the key that picks it.
            if (icons.TryGetValue(note.tool, out var icon))
                UiKit.Box(root, Vector2.zero, Vector2.one * CircleSize * 0.6f, Color.white, icon).preserveAspect = true;
            var badge = UiKit.Box(root, new Vector2(52, 52), new Vector2(56, 56), UiKit.Outline, UiKit.Circle);
            KeyText(badge.transform, ToolKeys.Label(slot), 30, Vector2.zero, new Vector2(48, 40));
            if (note.type != NoteType.Tap)
                UiKit.Title(root, note.type == NoteType.IncisionSlider ? "DRAG" : "HOLD", 24,
                    new Vector2(0, -52), new Vector2(120, 30));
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

        /// <summary>A key's name, shrunk to fit if it is a long one.</summary>
        private static Text KeyText(Transform parent, string key, int size, Vector2 position, Vector2 area)
        {
            var label = UiKit.Label(parent, key, size, position, area);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = size;
            return label;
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
            controls = Anchored(UiKit.Title(transform,
                "Mouse: aim      Z / X / Space: hit      tool keys: pick a tool      F: tool power", 30,
                Vector2.zero, new Vector2(1500, 40)), 0.5f, 0.45f);
            combo = Anchored(UiKit.Title(transform, "", 64, Vector2.zero, new Vector2(320, 90)), 0.09f, 0.12f);
            progress = Anchored(UiKit.Title(transform, "", 26, Vector2.zero, new Vector2(360, 70)), 0.1f, 0.045f);

            // All five tools are on the tray. A carried one also has a power.
            for (var i = 0; i < ToolKeys.Count; i++)
            {
                var x = (i - (ToolKeys.Count - 1) * 0.5f) * 190f;
                var fill = UiKit.Card(transform, Vector2.zero, new Vector2(182, 112), UiKit.Cream);
                var edge = (RectTransform)fill.transform.parent;
                edge.anchorMin = edge.anchorMax = new Vector2(0.5f, 0f);
                edge.anchoredPosition = new Vector2(x, 66);
                if (icons.TryGetValue(ToolKeys.Ids[i], out var sprite))
                    UiKit.Box(fill.transform, new Vector2(-46, 10), new Vector2(64, 64), Color.white, sprite)
                        .preserveAspect = true;
                KeyText(fill.transform, ToolKeys.Label(i), 38, new Vector2(40, 22), new Vector2(84, 44)).color =
                    UiKit.Ink;
                KeyText(fill.transform, ToolKeys.Names[i], 19, new Vector2(38, -14), new Vector2(98, 26)).color =
                    UiKit.Ink;
                toolStates.Add(UiKit.Label(fill.transform, "", 18, new Vector2(0, -39), new Vector2(166, 24)));
                toolBoxes.Add(fill);
                toolEdges.Add(edge.GetComponent<Image>());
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
            var pointer = UnifiedInputAdapter.PointerPosition;

            // The tool is read before the tap, so picking and hitting on one frame counts.
            var key = ToolKeys.Pressed();
            if (key >= 0) SelectTool(key);
            var grabbed = UnifiedInputAdapter.ClickPressed;
            if (grabbed) GrabFromTray(pointer);
            if (UnifiedInputAdapter.PowerPressed) UsePower();
            ApplyTools(now);

            // Taps are read before late notes expire, so a tap on the last frame still counts.
            var tapped = UnifiedInputAdapter.TapPressed;
            if (tapped && !sim.Holding) Tap(judgeTime, pointer);
            if (sim.Holding)
                sim.Hold(judgeTime, UnifiedInputAdapter.GrabHeld && PointerOnHold(sim.HeldIndex, pointer, now),
                    RightTool(sim.HeldIndex));
            sim.Tick(judgeTime);

            Refresh(now);
            arm.Follow(pointer, tapped || grabbed);

            var last = chart.Notes.Count == 0 ? 0 : chart.Notes[chart.Notes.Count - 1].EndTime;
            if (sim.Lost) BeginEnd("PATIENT LOST", UiKit.Red);
            else if (sim.Finished && now > last + 0.8) BeginEnd("SURGERY DONE", UiKit.Mint);
        }

        // ---- rules on screen -------------------------------------------------

        private bool RightTool(int index) => index < circles.Count && ToolSlotOf(circles[index].note) == held;

        private void Tap(double judgeTime, Vector2 pointer)
        {
            var note = sim.Run.nextNote;
            if (PointerOver(note, pointer)) sim.Press(judgeTime, RightTool(note));
            // Nothing took the tap: the pointer was beside the circle, or it was much too early.
            if (sim.Run.nextNote == note && !sim.Holding) Hurt();
        }

        /// <summary>Puts a tool in the hand. 0 Scalpel to 4 Bone Saw.</summary>
        public void SelectTool(int slot)
        {
            if (ending || slot < 0 || slot >= ToolKeys.Count || slot == held) return;
            held = slot;
            Sfx.Play(CueSynth.Clamp);
        }

        /// <summary>The right hand may also click a tool on the tray.</summary>
        private void GrabFromTray(Vector2 pointer)
        {
            for (var i = 0; i < toolEdges.Count; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(ToolSlot(i), pointer, null))
                    SelectTool(i);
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

        /// <summary>The held tool's power, if it is carried. A power that would do nothing is not spent.</summary>
        public void UsePower()
        {
            var id = ToolKeys.Ids[held];
            var slot = belt.SlotOf(id);
            var now = clock.Now;
            if (ending || !belt.CanUse(slot, now)) return;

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
            Sfx.Play(CueSynth.Buy);
        }

        private void ApplyTools(double now)
        {
            sim.BloodPerMiss = belt.IsActive(ToolIds.SuctionTip, now)
                ? ToolRules.SuctionBloodPerMiss : SurgeryRules.BloodLostPerMiss;
            sim.GoodCountsAsPerfect = belt.IsActive(ToolIds.BoneSaw, now);

            var scale = belt.IsActive(ToolIds.Scalpel, now) ? ToolRules.ScalpelCircleScale : 1f;
            if (scale != circleScale)
            {
                circleScale = scale;
                foreach (var circle in circles) circle.root.localScale = Vector3.one * scale;
            }

            var next = sim.Run.nextNote;
            var wanted = next < circles.Count ? ToolSlotOf(circles[next].note) : -1;
            for (var i = 0; i < toolStates.Count; i++)
            {
                var slot = belt.SlotOf(ToolKeys.Ids[i]);
                var active = slot < 0 ? 0f : belt.ActiveLeft(slot, now);
                var wait = slot < 0 ? 0f : belt.RechargeLeft(slot, now);
                var state = slot < 0 ? "" : active > 0f ? $"ON {Mathf.CeilToInt(active)}s"
                    : wait > 0f ? $"power {Mathf.CeilToInt(wait)}s" : "power ready";
                // What the next circle asks for is called out until it is in the hand.
                var asked = i == wanted && i != held;
                toolStates[i].text = asked ? "NEXT" : i == held ? "IN HAND" : state;
                toolStates[i].color = asked ? UiKit.Red : wait > 0f ? UiKit.Grape : new Color32(24, 140, 90, 255);
                toolBoxes[i].color = i == held ? (Color)ToolColors[i] : active > 0f ? (Color)UiKit.Mint : UiKit.Cream;
                toolEdges[i].color = asked ? (Color)UiKit.Gold : UiKit.Outline;
                toolEdges[i].transform.localScale = Vector3.one * (i == held ? 1.1f : 1f);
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

            if (icons.TryGetValue(ToolKeys.Ids[this.held], out var icon)) arm.HoldTool(icon);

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
            var waiting = run.nextNote == 0 && untilFirst > ApproachSeconds;
            center.text = waiting ? "GET READY" : "";
            controls.gameObject.SetActive(waiting);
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
            var note = circles[hit.noteIndex].note;
            var needed = ToolSlotOf(note);
            feedback.text = hit.grade == HitGrade.Bad
                ? $"BAD  -  wrong tool, it needed {ToolKeys.Names[needed]} [{ToolKeys.Label(needed)}]"
                : double.IsNaN(hit.error) ? word : $"{word}  {hit.error * 1000:+0;-0;0} ms";
            feedback.color = color;

            // A bad hit or a miss gets the patient's cry instead, from Hurt below.
            var failed = hit.grade == HitGrade.Miss || hit.grade == HitGrade.Bad;
            if (!failed)
                Sfx.Play(hit.grade == HitGrade.Perfect ? CueSynth.Perfect : CueSynth.Good);

            var at = failed ? new Vector2(note.x, note.y) : new Vector2(note.endX, note.endY);
            Burst(at, word, color);
            if (!failed) return;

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
                bads = sim.Run.bads, misses = sim.Run.misses, maxCombo = sim.Run.maxCombo, coins = coins, totalCoins = saved.coins
            };
            Flow.Go(GameState.PostOpShop);
        }

        public override void Cancel() => Flow.Go(GameState.CaseDrawer);

        private void OnDestroy() => lens?.Destroy();
    }
}
```

### UI/ToolShopController.cs

```csharp
using System;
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
        private readonly List<Text> slotKeys = new List<Text>();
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

            UiKit.Label(panel, "CARRIED POWERS  (hold that tool in surgery, then press F)", 26, new Vector2(0, 232), new Vector2(900, 36))
                .color = UiKit.Ink;
            for (var i = 0; i < Inventory.MaxLoadout; i++)
            {
                var slot = UiKit.Card(panel, new Vector2((i - 2) * 250, 140), new Vector2(230, 140), UiKit.Cream).transform;
                slotIcons.Add(UiKit.Box(slot, new Vector2(10, 14), new Vector2(92, 92), Color.white));
                slotNames.Add(UiKit.Label(slot, "", 22, new Vector2(0, -46), new Vector2(214, 30)));
                slotNames[i].color = UiKit.Ink;
                slotKeys.Add(UiKit.Label(slot, "", 28, new Vector2(-80, 40), new Vector2(60, 40)));
                slotKeys[i].color = UiKit.Grape;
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
                : $"Accuracy {result.accuracy}%      Perfect {result.perfects}   Good {result.goods}   Bad {result.bads}   Miss {result.misses}" +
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
                // The key that picks this tool in surgery.
                var key = tool != null ? Array.IndexOf(ToolKeys.Ids, tool.toolId) : -1;
                slotKeys[i].text = key >= 0 ? $"[{ToolKeys.Label(key)}]" : "";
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

### UI/SettingsPanel.cs

```csharp
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>Volume sliders, hit timing, tool keys and full screen.</summary>
    public static class SettingsPanel
    {
        public static GameObject Show(Transform parent, Action onClose)
        {
            var dim = UiKit.Box(UiKit.Fill(parent, "Settings"), Vector2.zero, new Vector2(4000, 4000), UiKit.Shade);
            dim.raycastTarget = true;
            var root = dim.transform.parent.gameObject;
            var card = UiKit.Card(dim.transform, Vector2.zero, new Vector2(1100, 900), UiKit.Pink).transform;
            UiKit.Title(card, "SETTINGS", 56, new Vector2(0, 385), new Vector2(900, 70));

            Row(card, 285, "Master", 0, 100, GameSettings.MasterVolume, "%", v => GameSettings.MasterVolume = v);
            Row(card, 195, "Music (BGM)", 0, 100, GameSettings.MusicVolume, "%", v => GameSettings.MusicVolume = v);
            Row(card, 105, "Sound effects", 0, 100, GameSettings.SoundVolume, "%", v => GameSettings.SoundVolume = v);
            Row(card, 15, "Hit timing", -GameSettings.OffsetLimit, GameSettings.OffsetLimit, GameSettings.HitOffsetMs,
                " ms", v => GameSettings.HitOffsetMs = v);
            UiKit.Label(card, "Raise hit timing if your hits keep showing as late.", 24, new Vector2(0, -35),
                new Vector2(900, 34)).color = UiKit.Ink;

            UiKit.Title(card, "TOOL KEYS", 34, new Vector2(0, -95), new Vector2(600, 44));
            var remapper = root.AddComponent<KeyRemapper>();
            remapper.Build(card, -175);

            Text screen = null;
            var toggle = UiKit.Button(card, "", new Vector2(-340, -360), new Vector2(340, 80), UiKit.Cream, () =>
            {
                var full = !Screen.fullScreen;
                Screen.fullScreen = full;
                screen.text = FullScreenText(full); // the screen itself changes a frame later
            });
            screen = toggle.GetComponentInChildren<Text>();
            screen.text = FullScreenText(Screen.fullScreen);
            UiKit.Button(card, "Reset keys", new Vector2(0, -360), new Vector2(280, 80), UiKit.Cream, remapper.ResetKeys);
            UiKit.Button(card, "Back  (Esc)", new Vector2(340, -360), new Vector2(340, 80), UiKit.Mint, onClose);

            return root;
        }

        private static string FullScreenText(bool on) => on ? "Full screen: on" : "Full screen: off";

        private static void Row(Transform card, float y, string name, int min, int max, int value, string unit,
            Action<int> store)
        {
            UiKit.Label(card, name, 32, new Vector2(-370, y), new Vector2(300, 50)).color = UiKit.Ink;
            var shown = UiKit.Label(card, value + unit, 32, new Vector2(400, y), new Vector2(180, 50));
            shown.color = UiKit.Ink;
            UiKit.Slider(card, new Vector2(50, y), 480, min, max, value, v =>
            {
                var whole = Mathf.RoundToInt(v);
                store(whole);
                shown.text = whole + unit;
            });
        }
    }
}
```

### UI/KeyRemapper.cs

```csharp
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>The tool key buttons of the Settings panel. It waits for the new key.</summary>
    public sealed class KeyRemapper : MonoBehaviour
    {
        private const string Help = "Click a tool, then press its new key.   Z / X / Space: hit    F: tool power";

        private readonly Button[] buttons = new Button[ToolKeys.Count];
        private readonly Text[] labels = new Text[ToolKeys.Count];
        private Text message;
        private int waiting = -1;

        /// <summary>The tool waiting for a key, or -1.</summary>
        public int Waiting => waiting;
        public string Message => message.text;

        /// <summary>Adds the buttons to the card, in a row at height y.</summary>
        public void Build(Transform card, float y)
        {
            for (var i = 0; i < ToolKeys.Count; i++)
            {
                var slot = i;
                buttons[i] = UiKit.Button(card, "", new Vector2((i - 2) * 205, y), new Vector2(196, 100), UiKit.Cream,
                    () => Capture(slot));
                labels[i] = buttons[i].GetComponentInChildren<Text>();
                labels[i].fontSize = 28;
            }
            message = UiKit.Label(card, Help, 24, new Vector2(0, y - 85), new Vector2(1040, 34));
            message.color = UiKit.Ink;
            Refresh();
        }

        /// <summary>Starts waiting for a key for one tool.</summary>
        public void Capture(int slot)
        {
            waiting = slot;
            ToolKeys.Listening = true;
            message.text = $"Press a key for {ToolKeys.Names[slot]}.  Esc cancels.";
            Refresh();
        }

        /// <summary>The key that was pressed while waiting.</summary>
        public void Give(Key key)
        {
            if (waiting < 0) return;

            if (key == Key.Escape)
            {
                Stop(Help);
                return;
            }
            if (!ToolKeys.IsAllowed(key))
            {
                message.text = "That key is used by the game. Press another one.";
                return;
            }

            var other = -1;
            for (var i = 0; i < ToolKeys.Count; i++)
                if (i != waiting && ToolKeys.Get(i) == key) other = i;
            ToolKeys.Assign(waiting, key);
            Stop(other < 0
                ? $"{ToolKeys.Names[waiting]} now uses {ToolKeys.Label(waiting)}."
                : $"Swapped: {ToolKeys.Names[waiting]} now uses {ToolKeys.Label(waiting)}, " +
                  $"{ToolKeys.Names[other]} uses {ToolKeys.Label(other)}.");
        }

        public void ResetKeys()
        {
            ToolKeys.ResetDefaults();
            Stop("The tool keys are 1 to 5 again.");
        }

        private void Stop(string words)
        {
            waiting = -1;
            ToolKeys.Listening = false;
            message.text = words;
            Refresh();
        }

        private void Refresh()
        {
            for (var i = 0; i < ToolKeys.Count; i++)
            {
                labels[i].text = $"{ToolKeys.Names[i]}\n{(i == waiting ? "press a key" : "[" + ToolKeys.Label(i) + "]")}";
                buttons[i].targetGraphic.color = i == waiting ? UiKit.Gold : UiKit.Cream;
            }
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (waiting < 0 || keyboard == null) return;

            foreach (var key in keyboard.allKeys)
            {
                if (key == null || !key.wasPressedThisFrame) continue;
                Give(key.keyCode);
                return;
            }
        }

        // The panel closed while waiting.
        private void OnDisable()
        {
            waiting = -1;
            ToolKeys.Listening = false;
        }
    }
}
```

### Persistence/ToolKeys.cs

```csharp
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Potter
{
    /// <summary>
    /// The key for each of the five tools in surgery, kept in PlayerPrefs. No two tools ever
    /// share a key.
    /// </summary>
    public static class ToolKeys
    {
        public const int Count = 5;
        private const string Prefix = "potter.key.";

        /// <summary>Scalpel, Scissors, Hemostat, Suction, Bone Saw.</summary>
        public static readonly string[] Ids = { "scalpel", "scissors", "hemostat", "suction_tip", "bone_saw" };
        public static readonly string[] Names = { "Scalpel", "Scissors", "Hemostat", "Suction", "Bone Saw" };
        private static readonly Key[] Defaults = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };

        private static Key[] keys;
        private static bool listening;
        private static int listenedUntil = -1;

#if UNITY_EDITOR
        // Play Mode tests press a tool key with these, because an unfocused editor gets no keyboard.
        public static int TestPressedSlot = -1;
        public static int TestPressedFrame = -1;
#endif

        /// <summary>True while the settings panel waits for a new key.</summary>
        public static bool Listening
        {
            get => listening;
            set
            {
                if (listening && !value) listenedUntil = Time.frameCount;
                listening = value;
            }
        }

        /// <summary>
        /// Listening, or it ended this frame. Esc, Enter and the number keys are left alone then.
        /// </summary>
        public static bool Busy => listening || Time.frameCount <= listenedUntil;

        // Domain reload is off, so the statics are cleared by hand when Play starts.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            keys = null;
            listening = false;
            listenedUntil = -1;
#if UNITY_EDITOR
            TestPressedSlot = -1;
            TestPressedFrame = -1;
#endif
        }

        public static Key Get(int slot)
        {
            if (keys == null) Load();
            return keys[slot];
        }

        /// <summary>The key as it is written on screen.</summary>
        public static string Label(int slot)
        {
            var key = Get(slot);
            if (key >= Key.Digit1 && key <= Key.Digit9) return (key - Key.Digit1 + 1).ToString();
            if (key == Key.Digit0) return "0";
            if (key >= Key.Numpad0 && key <= Key.Numpad9) return "Num " + (key - Key.Numpad0);
            return key.ToString();
        }

        /// <summary>False for the keys the game or the system already uses.</summary>
        public static bool IsAllowed(Key key)
        {
            // Past OEM5 there are no keys that can be read the same way.
            if (key <= Key.None || key > Key.OEM5) return false;
            switch (key)
            {
                case Key.Escape:
                case Key.Enter:
                case Key.NumpadEnter:
                case Key.Space:
                case Key.Z:
                case Key.X:
                case Key.F: // uses the held tool's power
                case Key.LeftMeta:
                case Key.RightMeta:
                case Key.PrintScreen:
                case Key.ContextMenu:
                    return false;
                default:
                    return true;
            }
        }

        /// <summary>
        /// Gives a tool a key. A tool that already had it takes the old key, so the two swap.
        /// False if the key may not be used.
        /// </summary>
        public static bool Assign(int slot, Key key)
        {
            if (!IsAllowed(key)) return false;

            var old = Get(slot);
            for (var i = 0; i < Count; i++)
                if (i != slot && keys[i] == key) keys[i] = old;
            keys[slot] = key;
            Save();
            return true;
        }

        public static void ResetDefaults()
        {
            keys = (Key[])Defaults.Clone();
            Save();
        }

        /// <summary>The slot whose key went down this frame, or -1.</summary>
        public static int Pressed()
        {
#if UNITY_EDITOR
            if (Time.frameCount == TestPressedFrame) return TestPressedSlot;
#endif
            var keyboard = Keyboard.current;
            if (keyboard == null) return -1;
            for (var i = 0; i < Count; i++)
                if (keyboard[Get(i)].wasPressedThisFrame) return i;
            return -1;
        }

        /// <summary>A bad or doubled key in the stored set puts all five back.</summary>
        private static void Load()
        {
            var stored = new Key[Count];
            for (var i = 0; i < Count; i++)
            {
                stored[i] = (Key)PlayerPrefs.GetInt(Prefix + Ids[i], (int)Defaults[i]);
                if (!IsAllowed(stored[i]) || Array.IndexOf(stored, stored[i]) != i)
                {
                    ResetDefaults();
                    return;
                }
            }
            keys = stored;
        }

        private static void Save()
        {
            for (var i = 0; i < Count; i++) PlayerPrefs.SetInt(Prefix + Ids[i], (int)keys[i]);
            PlayerPrefs.Save();
        }
    }
}
```

### Input/UnifiedInputAdapter.cs

```csharp
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Potter
{
    /// <summary>Mouse and keyboard reads for the Input System.</summary>
    public static class UnifiedInputAdapter
    {
#if UNITY_EDITOR
        // Play Mode tests drive the pointer with these, because an unfocused editor gets no mouse.
        public static Vector2? TestPointer;
        public static int TestDownFrame = -1;
        public static bool TestHeld;
        public static int TestTapFrame = -1;
#endif

        public static bool CancelPressed =>
            Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

        public static bool ConfirmPressed =>
            Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame;

        /// <summary>The number key 1-9 pressed this frame, or -1.</summary>
        public static int NumberPressed
        {
            get
            {
                var keyboard = Keyboard.current;
                if (keyboard == null) return -1;
                for (var i = 0; i < 9; i++)
                    if (keyboard[Key.Digit1 + i].wasPressedThisFrame) return i + 1;
                return -1;
            }
        }

        /// <summary>Left mouse button went down this frame.</summary>
        public static bool ClickPressed
        {
            get
            {
#if UNITY_EDITOR
                if (Time.frameCount == TestDownFrame) return true;
#endif
                return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            }
        }

        public static bool ClickHeld
        {
            get
            {
#if UNITY_EDITOR
                if (TestHeld) return true;
#endif
                return Mouse.current != null && Mouse.current.leftButton.isPressed;
            }
        }

        /// <summary>Z, X or Space went down: the left hand hits the circle under the pointer.</summary>
        public static bool TapPressed
        {
            get
            {
#if UNITY_EDITOR
                if (Time.frameCount == TestTapFrame) return true;
#endif
                var keyboard = Keyboard.current;
                return keyboard != null && (keyboard.zKey.wasPressedThisFrame || keyboard.xKey.wasPressedThisFrame
                                            || keyboard.spaceKey.wasPressedThisFrame);
            }
        }

        /// <summary>True while a slider or hold is kept: a tap key, or the mouse button that grabs it.</summary>
        public static bool GrabHeld
        {
            get
            {
                var keyboard = Keyboard.current;
                var mouse = Mouse.current;
                return ClickHeld
                       || (keyboard != null && (keyboard.zKey.isPressed || keyboard.xKey.isPressed
                                                || keyboard.spaceKey.isPressed))
                       || (mouse != null && mouse.rightButton.isPressed);
            }
        }

        /// <summary>F: uses the power of the held tool.</summary>
        public static bool PowerPressed =>
            Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;

        /// <summary>Mouse position in screen pixels.</summary>
        public static Vector2 PointerPosition
        {
            get
            {
#if UNITY_EDITOR
                if (TestPointer.HasValue) return TestPointer.Value;
#endif
                return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            }
        }
    }
}
```

### Gameplay/Surgery/SurgeryChart.cs

```csharp
using System;
using System.Collections.Generic;

namespace Potter
{
    public enum NoteType { Tap, IncisionSlider, ClampHold }

    public struct SurgeryNote
    {
        /// <summary>Seconds from the start of the song.</summary>
        public double time;
        /// <summary>How long a slider or hold lasts. 0 for a tap.</summary>
        public double duration;
        /// <summary>A hit this close to the beat counts.</summary>
        public double window;
        public NoteType type;
        /// <summary>The tool id the player must be holding to hit this note.</summary>
        public string tool;
        /// <summary>Viewport position: 0 to 1, from the bottom left of the screen.</summary>
        public float x, y;
        /// <summary>Where a slider ends.</summary>
        public float endX, endY;
        /// <summary>The number shown in the circle, 1 to 4.</summary>
        public int number;

        public double EndTime => time + duration;
    }

    /// <summary>The notes of one surgery: on the song's beat grid, at random places on screen.</summary>
    public sealed class SurgeryChart
    {
        /// <summary>No circle is due before this many seconds of song.</summary>
        public const double FirstNoteAfter = 2.5;
        /// <summary>How long one surgery lasts.</summary>
        public const double PlaySeconds = 60.0;

        // The part of the screen circles may use. The HUD and the tool bar stay outside it.
        public const float MinX = 0.22f, MaxX = 0.78f, MinY = 0.25f, MaxY = 0.72f;

        private const float ScreenW = 1920f, ScreenH = 1080f;
        private const float MinApart = 180f, MinStep = 200f, MaxStep = 520f;

        private static readonly string[] Tools =
            { ToolIds.Scalpel, ToolIds.Scissors, ToolIds.Hemostat, ToolIds.SuctionTip, ToolIds.BoneSaw };
        /// <summary>How many circles in a row ask for the same tool: easy, medium, hard.</summary>
        private static readonly int[] PhraseNotes = { 8, 6, 4 };

        public IReadOnlyList<SurgeryNote> Notes { get; private set; }
        public double BeatSeconds { get; private set; }
        public double FirstBeat { get; private set; }
        public double OrganEventTime { get; private set; }

        public static SurgeryChart Generate(double bpm, double firstBeat, int difficulty, double songSeconds, int seed)
        {
            var random = new Random(seed);
            var beat = 60.0 / Math.Max(1.0, bpm);
            var window = DifficultyRules.Window(difficulty);
            var level = DifficultyRules.Index(difficulty);
            // A very fast song is played on every other beat.
            var unit = beat < 0.4 ? beat * 2 : beat;

            var start = (int)Math.Ceiling((FirstNoteAfter - firstBeat) / unit);
            var startTime = firstBeat + start * unit;
            var stopTime = Math.Min(songSeconds - 3.0, startTime + PlaySeconds);

            var notes = new List<SurgeryNote>();
            var places = new List<(float x, float y)>();
            var freeFrom = 0.0; // the earliest step the next note may start on

            for (var step = 0; startTime + step * unit <= stopTime; step++)
            {
                if (level == 0 && step % 2 != 0) continue;
                if (level == 1 && step % 4 == 3) continue;
                if (step < freeFrom - 1e-6) continue;

                var time = startTime + step * unit;
                var turn = notes.Count % 8;
                var type = turn == 3 ? NoteType.IncisionSlider : turn == 6 ? NoteType.ClampHold : NoteType.Tap;
                var duration = type == NoteType.Tap ? 0.0 : unit * 2;
                if (time + duration > stopTime) { type = NoteType.Tap; duration = 0; }

                var place = NextPlace(random, places);
                var note = new SurgeryNote
                {
                    time = time,
                    duration = duration,
                    window = window,
                    type = type,
                    x = place.x, y = place.y, endX = place.x, endY = place.y,
                    number = notes.Count % 4 + 1
                };
                places.Add(place);
                if (type == NoteType.IncisionSlider)
                {
                    var end = Cut(random, place);
                    note.endX = end.x;
                    note.endY = end.y;
                    places.Add(end);
                }
                notes.Add(note);
                freeFrom = step + (type == NoteType.Tap ? 0.0 : 2.5);

                if (level == 2 && type == NoteType.Tap && step % 8 == 6 && time + unit * 0.5 <= stopTime)
                {
                    var extra = NextPlace(random, places);
                    places.Add(extra);
                    notes.Add(new SurgeryNote
                    {
                        time = time + unit * 0.5,
                        window = window,
                        type = NoteType.Tap,
                        x = extra.x, y = extra.y, endX = extra.x, endY = extra.y,
                        number = notes.Count % 4 + 1
                    });
                    freeFrom = step + 1;
                }
            }

            TagTools(random, notes, PhraseNotes[level]);

            var organAt = notes.Count == 0 ? double.MaxValue
                : notes[(int)(notes.Count * (0.35 + random.NextDouble() * 0.25))].time;
            return new SurgeryChart
            {
                Notes = notes, BeatSeconds = beat, FirstBeat = firstBeat, OrganEventTime = organAt
            };
        }

        /// <summary>One tool for a run of circles, then a different one. The first run is the Scalpel.</summary>
        private static void TagTools(Random random, List<SurgeryNote> notes, int phrase)
        {
            var tool = 0;
            for (var i = 0; i < notes.Count; i++)
            {
                if (i > 0 && i % phrase == 0) tool = (tool + 1 + random.Next(Tools.Length - 1)) % Tools.Length;
                var note = notes[i];
                note.tool = Tools[tool];
                notes[i] = note;
            }
        }

        private static float Distance((float x, float y) a, (float x, float y) b)
        {
            var dx = (a.x - b.x) * ScreenW;
            var dy = (a.y - b.y) * ScreenH;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        private static float Range(Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

        /// <summary>A random spot a comfortable reach from the last one and clear of the recent ones.</summary>
        private static (float x, float y) NextPlace(Random random, List<(float x, float y)> places)
        {
            var best = (x: 0.5f, y: 0.5f);
            var bestClear = -1f;
            for (var attempt = 0; attempt < 60; attempt++)
            {
                var spot = (x: Range(random, MinX, MaxX), y: Range(random, MinY, MaxY));
                var clear = float.MaxValue;
                for (var i = Math.Max(0, places.Count - 4); i < places.Count; i++)
                    clear = Math.Min(clear, Distance(spot, places[i]));
                var step = places.Count == 0 ? MinStep : Distance(spot, places[places.Count - 1]);
                if (clear >= MinApart && step >= MinStep && step <= MaxStep) return spot;
                if (clear > bestClear) { best = spot; bestClear = clear; }
            }
            return best;
        }

        /// <summary>The far end of a cut: mostly sideways, so the line is easy to follow.</summary>
        private static (float x, float y) Cut(Random random, (float x, float y) from)
        {
            var dx = Range(random, 260f, 400f) / ScreenW * (random.Next(2) == 0 ? -1f : 1f);
            var dy = Range(random, -120f, 120f) / ScreenH;
            var x = from.x + dx < MinX || from.x + dx > MaxX ? from.x - dx : from.x + dx;
            var y = from.y + dy < MinY || from.y + dy > MaxY ? from.y - dy : from.y + dy;
            return (x, y);
        }
    }
}
```

### Gameplay/Surgery/SurgerySim.cs

```csharp
using System;

namespace Potter
{
    public struct HitResult
    {
        public HitGrade grade;
        /// <summary>Negative is early. NaN when the note ran out or a hold was let go.</summary>
        public double error;
        public int noteIndex;
    }

    /// <summary>Surgery rules with no Unity objects, so they can be tested with made-up times.</summary>
    public sealed class SurgerySim
    {
        private readonly SurgeryChart chart;
        private HitGrade heldGrade;
        private double heldError;
        private double lastTick = double.NaN;

        public SurgeryRun Run { get; }
        public PatientVitalsEngine Vitals { get; }
        /// <summary>Tools may change these two while they are on.</summary>
        public float BloodPerMiss { get; set; } = SurgeryRules.BloodLostPerMiss;
        public bool GoodCountsAsPerfect { get; set; }
        /// <summary>True once there is no blood left. Nothing more is judged.</summary>
        public bool Lost => Vitals.IsFailState;
        /// <summary>True from the press on a slider or hold until it is judged.</summary>
        public bool Holding { get; private set; }
        public int HeldIndex => Holding ? Run.nextNote : -1;
        public event Action<HitResult> Judged;
        /// <summary>A slider or hold was started. It is judged later.</summary>
        public event Action<int> HoldStarted;
        public event Action OrganFailed;

        public SurgerySim(SurgeryChart chart, SurgeryRun run)
        {
            this.chart = chart;
            Run = run;
            Vitals = new PatientVitalsEngine(run);
        }

        public bool Finished => Run.nextNote >= chart.Notes.Count;

        /// <summary>
        /// A tap on the next circle. The caller checks that the pointer is on it, and says whether
        /// the player holds the tool the circle asks for.
        /// </summary>
        public void Press(double time, bool rightTool = true)
        {
            if (Finished || Holding || Lost) return;

            var note = chart.Notes[Run.nextNote];
            var error = time - note.time;
            if (error < -SurgeryRules.EarlyReach) return;

            var grade = SurgeryRules.Judge(error, note.window);
            if (!rightTool) grade = HitGrade.Bad;
            if (grade == HitGrade.Good && GoodCountsAsPerfect) grade = HitGrade.Perfect;
            if (grade != HitGrade.Miss && grade != HitGrade.Bad && note.duration > 0)
            {
                Holding = true;
                heldGrade = grade;
                heldError = error;
                HoldStarted?.Invoke(Run.nextNote);
                return;
            }
            Apply(grade, error, Run.nextNote++);
        }

        /// <summary>
        /// Call every frame while <see cref="Holding"/>, before Tick. held is false once the button
        /// is up or the pointer has left the target. Changing tools part way scores Bad.
        /// </summary>
        public void Hold(double time, bool held, bool rightTool = true)
        {
            if (!Holding || Lost) return;

            var note = chart.Notes[Run.nextNote];
            var progress = (time - note.time) / note.duration;
            if (!rightTool)
            {
                Holding = false;
                Apply(HitGrade.Bad, double.NaN, Run.nextNote++);
                return;
            }
            if (held && progress < 1.0) return;

            Holding = false;
            var complete = progress >= SurgeryRules.HoldToComplete - 1e-9;
            Apply(complete ? heldGrade : HitGrade.Miss, complete ? heldError : double.NaN, Run.nextNote++);
        }

        public void RestoreBlood(float amount) => Run.blood = Math.Min(100f, Run.blood + amount);

        public void Tick(double time)
        {
            if (!Lost && !Finished && !double.IsNaN(lastTick))
                Vitals.Drain(Math.Max(0.0, time) - Math.Max(0.0, lastTick)); // not before the song starts
            lastTick = time;

            while (!Finished && !Holding && !Lost
                   && time - chart.Notes[Run.nextNote].time > chart.Notes[Run.nextNote].window + 1e-9)
            {
                var index = Run.nextNote++;
                Apply(HitGrade.Miss, double.NaN, index);
            }

            if (Lost || Finished) return;

            if (!Run.organDone && !Run.organActive && time >= chart.OrganEventTime)
            {
                Run.organActive = true;
                Run.organHits = 0;
                Run.organDeadline = OrganDeadline(time);
            }
            else if (Run.organActive && time >= Run.organDeadline)
            {
                Run.organActive = false;
                Run.organDone = true;
                Run.blood = Math.Max(0f, Run.blood - SurgeryRules.OrganFailBloodLost);
                OrganFailed?.Invoke();
            }
        }

        /// <summary>The time limit, stretched if long notes would not leave enough of them.</summary>
        private double OrganDeadline(double time)
        {
            var last = Math.Min(chart.Notes.Count - 1, Run.nextNote + SurgeryRules.OrganHitsNeeded); // one to spare
            return Math.Max(time + SurgeryRules.OrganTimeLimit, chart.Notes[last].EndTime + chart.Notes[last].window);
        }

        private void Apply(HitGrade grade, double error, int noteIndex)
        {
            if (grade == HitGrade.Miss || grade == HitGrade.Bad)
            {
                var cost = BloodPerMiss;
                if (grade == HitGrade.Miss) Run.misses++;
                else
                {
                    Run.bads++;
                    cost = Math.Min(cost, SurgeryRules.BloodLostPerBad);
                }
                Run.combo = 0;
                Run.missStreak++;
                Run.blood = Math.Max(0f, Run.blood - cost);
                Vitals.OnMiss();
                if (Run.organActive) Run.organHits = 0;
            }
            else
            {
                Run.missStreak = 0;
                Run.maxCombo = Math.Max(Run.maxCombo, ++Run.combo);
                if (grade == HitGrade.Perfect)
                {
                    Run.perfects++;
                    Run.blood = Math.Min(100f, Run.blood + SurgeryRules.BloodGainedPerPerfect);
                }
                else
                {
                    Run.goods++;
                }

                if (Run.organActive && ++Run.organHits >= SurgeryRules.OrganHitsNeeded)
                {
                    Run.organActive = false;
                    Run.organDone = true;
                }
            }

            Judged?.Invoke(new HitResult { grade = grade, error = error, noteIndex = noteIndex });
        }
    }
}
```

### Gameplay/Surgery/SurgeryRules.cs

```csharp
using System;

namespace Potter
{
    /// <summary>Bad is a hit with the wrong tool.</summary>
    public enum HitGrade { Perfect, Good, Bad, Miss }

    /// <summary>Tuning numbers for surgery. Times are in seconds.</summary>
    public static class SurgeryRules
    {
        /// <summary>A hit this close to the beat, as a share of the window, is Perfect.</summary>
        public const double PerfectShare = 0.5;
        /// <summary>A click on a circle this early spends it as a miss. Earlier clicks are ignored.</summary>
        public const double EarlyReach = 0.400;
        /// <summary>A slider or hold counts once this share of it has been held.</summary>
        public const double HoldToComplete = 0.6;

        public const float BloodLostPerMiss = 9f;
        /// <summary>The wrong tool costs less than missing, unless a tool makes a miss cheaper still.</summary>
        public const float BloodLostPerBad = 6f;
        public const float BloodGainedPerPerfect = 1f;
        public const double OrganTimeLimit = 10.0;
        public const int OrganHitsNeeded = 5;
        /// <summary>Blood lost when the organ timer runs out.</summary>
        public const float OrganFailBloodLost = 15f;

        public static HitGrade Judge(double errorSeconds, double window)
        {
            // The small tolerance keeps an error of exactly one window's length inside it.
            var distance = Math.Abs(errorSeconds) - 1e-9;
            if (distance <= window * PerfectShare) return HitGrade.Perfect;
            return distance <= window ? HitGrade.Good : HitGrade.Miss;
        }
    }

    /// <summary>The three difficulties: hit windows and pay.</summary>
    public static class DifficultyRules
    {
        private static readonly string[] Names = { "Easy", "Medium", "Hard" };
        /// <summary>A hit within this many seconds of the beat counts.</summary>
        private static readonly double[] Windows = { 0.140, 0.100, 0.070 };

        /// <summary>0, 1 or 2 for a case difficulty of 1, 2 or 3.</summary>
        public static int Index(int difficulty) => Math.Max(1, Math.Min(3, difficulty)) - 1;
        public static string Name(int difficulty) => Names[Index(difficulty)];
        public static double Window(int difficulty) => Windows[Index(difficulty)];

        /// <summary>Coins for a finished surgery. accuracy is 0 to 100.</summary>
        public static int Coins(int difficulty, int accuracy) => accuracy * (Index(difficulty) + 2);
    }
}
```

### Gameplay/Surgery/SurgeryRun.cs

```csharp
namespace Potter
{
    /// <summary>Progress of the current surgery.</summary>
    public sealed class SurgeryRun
    {
        public int nextNote;
        public float blood = 100f;
        public float anesthesia = 100f;
        public int missStreak;
        public int perfects;
        public int goods;
        public int combo;
        public int maxCombo;
        public int misses;
        /// <summary>Hits with the wrong tool.</summary>
        public int bads;

        public bool organActive;
        public bool organDone;
        public double organDeadline;
        public int organHits;

        /// <summary>0-100 over the given number of notes: a Perfect counts fully, a Good 70 percent.</summary>
        public int Accuracy(int noteCount) =>
            noteCount <= 0 ? 0 : (perfects * 100 + goods * 70) / noteCount;
    }
}
```

### Gameplay/ToolBelt.cs

```csharp
using System.Collections.Generic;

namespace Potter
{
    public static class ToolIds
    {
        public const string Scalpel = "scalpel";
        public const string Scissors = "scissors";
        public const string Hemostat = "hemostat";
        public const string SuctionTip = "suction_tip";
        public const string BoneSaw = "bone_saw";
    }

    /// <summary>How strong each tool is. Times are set on the tool assets.</summary>
    public static class ToolRules
    {
        public const float HemostatBlood = 15f;
        public const float ScalpelCircleScale = 1.2f;
        public const float SuctionBloodPerMiss = 6f;
        public const int ScissorsMaxBlood = 10;
    }

    /// <summary>
    /// The powers of the carried tools, with their timers. The caller passes the clock, so it
    /// works with song time.
    /// </summary>
    public sealed class ToolBelt
    {
        private readonly List<ToolSO> tools = new List<ToolSO>();
        private readonly List<double> activeUntil = new List<double>();
        private readonly List<double> readyAt = new List<double>();

        public int Count => tools.Count;
        public ToolSO this[int slot] => tools[slot];

        public ToolBelt(IEnumerable<string> equippedIds, IReadOnlyList<ToolSO> catalog)
        {
            foreach (var id in equippedIds)
            foreach (var tool in catalog)
            {
                if (tool.toolId != id || tools.Count >= Inventory.MaxLoadout) continue;
                tools.Add(tool);
                activeUntil.Add(double.NegativeInfinity);
                readyAt.Add(double.NegativeInfinity);
            }
        }

        /// <summary>The loadout from the save file. Empty if there is no tool catalog.</summary>
        public static ToolBelt FromSave()
        {
            var catalog = ToolCatalogSO.Load();
            if (catalog == null) return new ToolBelt(new string[0], new ToolSO[0]);
            var data = SaveStore.Update(save => Inventory.Normalize(save, catalog.Tools));
            return new ToolBelt(data.equippedTools, catalog.Tools);
        }

        public int SlotOf(string toolId) => tools.FindIndex(t => t.toolId == toolId);

        public float ActiveLeft(int slot, double now) => (float)System.Math.Max(0.0, activeUntil[slot] - now);
        public float RechargeLeft(int slot, double now) => (float)System.Math.Max(0.0, readyAt[slot] - now);

        public bool IsActive(string toolId, double now)
        {
            var slot = SlotOf(toolId);
            return slot >= 0 && now < activeUntil[slot];
        }

        /// <summary>True if the slot's key would do something now.</summary>
        public bool CanUse(int slot, double now) => slot >= 0 && slot < tools.Count && now >= readyAt[slot];

        /// <summary>Starts the effect and the recharge.</summary>
        public void Use(int slot, double now)
        {
            activeUntil[slot] = now + tools[slot].activeSeconds;
            readyAt[slot] = now + tools[slot].rechargeSeconds;
        }
    }
}
```

### Gameplay/Inventory.cs

```csharp
using System.Collections.Generic;

namespace Potter
{
    /// <summary>Rules for buying tools and filling the loadout. Changes the save data only.</summary>
    public static class Inventory
    {
        public const int MaxLoadout = 5;

        /// <summary>Gives the starter tools and drops anything that breaks the rules.</summary>
        public static void Normalize(CaseSaveData data, IReadOnlyList<ToolSO> tools)
        {
            var known = new HashSet<string>();
            foreach (var tool in tools) known.Add(tool.toolId);
            var seen = new HashSet<string>();
            // The Forceps became the Scalpel. A save that carried one carries the other.
            Rename(data.equippedTools, "forceps", ToolIds.Scalpel);
            Rename(data.ownedTools, "forceps", ToolIds.Scalpel);
            // Old saves may carry tools that are no longer in the game.
            data.equippedTools.RemoveAll(id => !known.Contains(id) || !seen.Add(id));

            foreach (var tool in tools)
                if (tool.starter && !data.ownedTools.Contains(tool.toolId))
                {
                    data.ownedTools.Add(tool.toolId);
                    // A new starter is equipped once. After that the player's choice is kept.
                    if (data.equippedTools.Count < MaxLoadout) data.equippedTools.Add(tool.toolId);
                }

            data.equippedTools.RemoveAll(id => !data.ownedTools.Contains(id));
            if (data.equippedTools.Count > MaxLoadout)
                data.equippedTools.RemoveRange(MaxLoadout, data.equippedTools.Count - MaxLoadout);
        }

        private static void Rename(List<string> ids, string from, string to)
        {
            var at = ids.IndexOf(from);
            if (at < 0) return;
            if (ids.Contains(to)) ids.RemoveAt(at);
            else ids[at] = to;
        }

        public static bool TryBuy(CaseSaveData data, ToolSO tool)
        {
            if (data.ownedTools.Contains(tool.toolId) || data.coins < tool.price) return false;
            data.coins -= tool.price;
            data.ownedTools.Add(tool.toolId);
            return true;
        }

        /// <summary>Takes a tool out, or puts it in if it is owned and a slot is free.</summary>
        public static bool TryToggle(CaseSaveData data, ToolSO tool)
        {
            if (data.equippedTools.Remove(tool.toolId)) return true;
            if (!data.ownedTools.Contains(tool.toolId) || data.equippedTools.Count >= MaxLoadout) return false;
            data.equippedTools.Add(tool.toolId);
            return true;
        }
    }
}
```

### Data/GameArtSO.cs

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

    /// <summary>One comic page of the intro.</summary>
    [Serializable]
    public struct ComicPage
    {
        [Tooltip("The page with its speech bubbles painted out.")]
        public Sprite page;
        [Tooltip("The bubbles, in reading order.")]
        public ArtPiece[] bubbles;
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
        [Tooltip("Holds the patient's photo.")]
        public Sprite paperClip;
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

        [Header("Intro cutscene")]
        public ComicPage[] comic;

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

### UI/UiKit.cs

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
        public static readonly Color32 Orange = new Color32(255, 138, 56, 255);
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
            grade == HitGrade.Perfect ? (Color)Gold : grade == HitGrade.Good ? (Color)Sky
            : grade == HitGrade.Bad ? (Color)Orange : (Color)Red;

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

### Editor/ArtBuilder.cs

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

        /// <summary>Which face on the sheet each case uses, left to right. Change these to swap patients.</summary>
        private static readonly (string caseId, int face)[] Patients =
        {
            ("Case_Appendix", 0), ("Case_Cardiac", 1), ("CASE-001", 2), ("Case_Spleen", 3)
        };

        private const int Faces = 4;

        /// <summary>One eye on a face card: its pupil and its heavy lid, in card pixels from the top left.</summary>
        private struct Eye
        {
            public float x, y, rx, ry, lidX, lidY, lidEndX, lidEndY;

            public Eye(float x, float y, float rx, float ry, float lidX, float lidY, float lidEndX, float lidEndY)
            {
                this.x = x;
                this.y = y;
                this.rx = rx;
                this.ry = ry;
                this.lidX = lidX;
                this.lidY = lidY;
                this.lidEndX = lidEndX;
                this.lidEndY = lidEndY;
            }
        }

        /// <summary>Left and right eye of each face.</summary>
        private static readonly Eye[][] Eyes =
        {
            new[] { new Eye(229, 374, 22, 23, 184, 357, 254, 350), new Eye(344, 372, 20, 22, 317, 349, 383, 354) },
            new[] { new Eye(218, 393, 21, 19, 176, 372, 245, 368), new Eye(338, 391, 20, 19, 307, 369, 370, 374) },
            new[] { new Eye(225, 377, 20, 21, 172, 358, 243, 352), new Eye(343, 372, 19, 20, 313, 352, 384, 357) },
            new[] { new Eye(229, 374, 19, 20, 176, 356, 248, 350), new Eye(345, 370, 19, 20, 318, 348, 383, 354) }
        };

        /// <summary>One face card cut from the sheet, with the black round its corners cleared.</summary>
        private static Pic FaceCard(Pic sheet, int face)
        {
            var width = sheet.w / Faces;
            var card = new Pic(width, sheet.h);
            for (var y = 0; y < card.h; y++)
            for (var x = 0; x < width; x++)
                card[x, y] = sheet[face * width + x, y];

            var todo = new Stack<int>();
            var seen = new bool[width * card.h];
            void Visit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= width || y >= card.h || seen[y * width + x]) return;
                seen[y * width + x] = true;
                var c = card[x, y];
                if (Mathf.Max(c.r, c.g, c.b) < 14) todo.Push(y * width + x);
            }
            for (var x = 0; x < width; x++)
            {
                Visit(x, 0);
                Visit(x, card.h - 1);
            }
            for (var y = 0; y < card.h; y++)
            {
                Visit(0, y);
                Visit(width - 1, y);
            }
            while (todo.Count > 0)
            {
                var at = todo.Pop();
                int x = at % width, y = at / width;
                card.p[at] = new Color32(0, 0, 0, 0);
                Visit(x - 1, y);
                Visit(x + 1, y);
                Visit(x, y - 1);
                Visit(x, y + 1);
            }
            return card;
        }

        /// <summary>Paints a shape with no outline.</summary>
        private static void Fill(Pic pic, Func<Vector2, float> distance, Color32 colour)
        {
            for (var y = 0; y < pic.h; y++)
            for (var x = 0; x < pic.w; x++)
                if (pic[x, y].a > 0)
                    Over(pic, x, y, colour, Mathf.Clamp01(0.5f - distance(new Vector2(x + 0.5f, y + 0.5f))));
        }

        /// <summary>The calm face is the sheet's own. In pain the eyes screw shut and the card turns red.</summary>
        private static string Portrait(Pic sheet, string caseId, int face, bool pain)
        {
            var pic = FaceCard(sheet, face);
            if (pain)
            {
                // Skin from the nose bridge, between the eyes and under any hair.
                var eyes = Eyes[face];
                var skin = pic[(int)eyes[0].x + 40, (int)eyes[0].y + 22];
                foreach (var eye in eyes)
                {
                    var e = eye;
                    Fill(pic, p => (new Vector2((p.x - e.x) / (e.rx + 4f), (p.y - e.y) / (e.ry + 4f)).magnitude - 1f)
                                   * Mathf.Min(e.rx, e.ry), skin);
                    Fill(pic, Bar(e.lidX, e.lidY, e.lidEndX, e.lidEndY, 11f), skin);
                }
                for (var side = 0; side < 2; side++)
                {
                    var e = eyes[side];
                    var outer = side == 0 ? -1f : 1f;
                    Fill(pic, Bar(e.x + 24f * outer, e.y - 20f, e.x - 18f * outer, e.y, 7f), Line);
                    Fill(pic, Bar(e.x - 18f * outer, e.y, e.x + 24f * outer, e.y + 18f, 7f), Line);
                }
                Paint(pic, Disc(eyes[1].x + 78f, eyes[1].y - 62f, 15f), new Color32(150, 220, 250, 255), 6f);
                var red = new Color32(214, 44, 60, 255);
                for (var i = 0; i < pic.p.Length; i++)
                {
                    var c = pic.p[i];
                    if (c.a == 0) continue;
                    Color32 mixed = Color32.Lerp(c, red, 0.28f);
                    mixed.a = c.a;
                    pic.p[i] = mixed;
                }
            }
            return Save(pic, $"portrait_{caseId}_{(pain ? "pain" : "calm")}");
        }

        // ---------------------------------------------------------------- intro comic

        /// <summary>One speech bubble: a point inside it, and any part of it that is not cream.</summary>
        private struct Bubble
        {
            public int x, y;
            public Vector2[] extra;
        }

        private static Bubble At(int x, int y, Vector2[] extra = null) => new Bubble { x = x, y = y, extra = extra };

        /// <summary>The bubbles of each page, in reading order.</summary>
        private static readonly Bubble[][] ComicBubbles =
        {
            new[] { At(1270, 545) },
            new[]
            {
                At(200, 265, Poly(64, 46, 96, 32, 122, 38, 134, 62, 188, 96, 182, 146, 138, 156, 96, 122, 64, 84)),
                At(1500, 350), At(95, 700), At(1420, 765)
            },
            new[] { At(1200, 865) }
        };

        private const int BubbleEdge = 11;

        private static bool Cream(Color32 c) => c.r > 222 && c.g > 212 && c.b > 196;

        /// <summary>The bubble round a point: the cream area, the words in it and its dark outline.</summary>
        private static bool[] BubbleMask(Pic page, Bubble bubble)
        {
            int w = page.w, h = page.h;
            if (!Cream(page[bubble.x, bubble.y]))
                throw new InvalidOperationException($"No bubble at {bubble.x},{bubble.y}: {page[bubble.x, bubble.y]}");

            var inside = new bool[w * h];
            var todo = new Stack<int>();
            void Visit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h || inside[y * w + x] || !Cream(page[x, y])) return;
                inside[y * w + x] = true;
                todo.Push(y * w + x);
            }
            Visit(bubble.x, bubble.y);
            while (todo.Count > 0)
            {
                var at = todo.Pop();
                int x = at % w, y = at / w;
                Visit(x - 1, y);
                Visit(x + 1, y);
                Visit(x, y - 1);
                Visit(x, y + 1);
            }
            if (bubble.extra != null)
            {
                var extra = Mask(w, h, bubble.extra, 0);
                for (var i = 0; i < inside.Length; i++) inside[i] |= extra[i];
            }

            // The words are holes in the cream: whatever cannot be reached from outside is inside.
            var outside = new bool[w * h];
            void Spread(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h || outside[y * w + x] || inside[y * w + x]) return;
                outside[y * w + x] = true;
                todo.Push(y * w + x);
            }
            for (var x = 0; x < w; x++)
            {
                Spread(x, 0);
                Spread(x, h - 1);
            }
            for (var y = 0; y < h; y++)
            {
                Spread(0, y);
                Spread(w - 1, y);
            }
            while (todo.Count > 0)
            {
                var at = todo.Pop();
                int x = at % w, y = at / w;
                Spread(x - 1, y);
                Spread(x + 1, y);
                Spread(x, y - 1);
                Spread(x, y + 1);
            }

            var mask = new bool[w * h];
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                if (outside[y * w + x]) continue;
                for (var dy = -BubbleEdge; dy <= BubbleEdge; dy++)
                for (var dx = -BubbleEdge; dx <= BubbleEdge; dx++)
                {
                    int px = x + dx, py = y + dy;
                    if (px >= 0 && py >= 0 && px < w && py < h && dx * dx + dy * dy <= BubbleEdge * BubbleEdge)
                        mask[py * w + px] = true;
                }
            }
            return mask;
        }

        /// <summary>Wall colour: not an outline, a shadow line, a bubble or paper.</summary>
        private static bool Wall(Color32 c)
        {
            var light = 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;
            return light > 55f && light < 150f;
        }

        /// <summary>
        /// Fills the masked area from the wall colour round it, so a page can show before its
        /// bubbles do. Lines and highlights next to the hole are not smeared into it.
        /// </summary>
        private static void PaintOut(Pic pic, bool[] mask)
        {
            int w = pic.w, h = pic.h;
            var known = new bool[mask.Length];
            var colour = new Color[mask.Length];
            var unknown = new List<int>();
            for (var i = 0; i < mask.Length; i++)
            {
                colour[i] = pic.p[i];
                if (mask[i]) unknown.Add(i);
                else known[i] = Wall(pic.p[i]);
            }
            var all = unknown.ToArray();

            var next = new List<int>();
            var ring = new List<int>();
            while (unknown.Count > 0)
            {
                next.Clear();
                ring.Clear();
                foreach (var at in unknown)
                {
                    var sum = Color.clear;
                    var count = 0;
                    for (var dy = -6; dy <= 6; dy += 2)
                    for (var dx = -6; dx <= 6; dx += 2)
                    {
                        int x = at % w + dx, y = at / w + dy;
                        if (x < 0 || y < 0 || x >= w || y >= h || !known[y * w + x]) continue;
                        sum += colour[y * w + x];
                        count++;
                    }
                    if (count == 0) next.Add(at);
                    else
                    {
                        colour[at] = sum / count;
                        ring.Add(at);
                    }
                }
                if (ring.Count == 0) break;
                foreach (var at in ring) known[at] = true;
                unknown.Clear();
                unknown.AddRange(next);
            }

            for (var pass = 0; pass < 400; pass++)
                foreach (var at in all)
                {
                    int x = at % w, y = at / w;
                    var sum = Color.clear;
                    var count = 0;
                    if (x > 0 && known[at - 1]) { sum += colour[at - 1]; count++; }
                    if (x < w - 1 && known[at + 1]) { sum += colour[at + 1]; count++; }
                    if (y > 0 && known[at - w]) { sum += colour[at - w]; count++; }
                    if (y < h - 1 && known[at + w]) { sum += colour[at + w]; count++; }
                    if (count > 0) colour[at] = sum / count;
                }

            // The dotted screen tone of the walls.
            foreach (var at in all)
            {
                var dot = new Vector2((at % w) % 12 - 6, (at / w) % 12 - 6).magnitude < 2.6f ? -0.035f : 0f;
                var c = colour[at];
                pic.p[at] = new Color(c.r + dot, c.g + dot, c.b + dot, 1f);
            }
        }

        private static void Comic(int number, out string page, out string[] bubbles, out Rect[] areas)
        {
            var source = Pic.Load($"comic_{number}.png");
            var back = new Pic(source.w, source.h);
            Array.Copy(source.p, back.p, source.p.Length);

            var spots = ComicBubbles[number - 1];
            bubbles = new string[spots.Length];
            areas = new Rect[spots.Length];
            var all = new bool[source.w * source.h];
            for (var i = 0; i < spots.Length; i++)
            {
                var mask = BubbleMask(source, spots[i]);
                var bounds = Bounds(source.w, source.h, mask, 2);
                bubbles[i] = Save(Cut(source, mask, bounds), $"comic_{number}_bubble_{i + 1}");
                areas[i] = ToRect(bounds);
                for (var k = 0; k < all.Length; k++) all[k] |= mask[k];
            }
            PaintOut(back, all);
            page = Save(back, $"comic_{number}_page");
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

        /// <summary>Two nested loops of wire.</summary>
        private static string PaperClip()
        {
            var pic = new Pic(96, 256);
            for (var i = 0; i < pic.p.Length; i++) pic.p[i] = new Color32(30, 14, 40, 0);
            Func<Vector2, float> Loop(float x, float top, float bottom, float radius) =>
                p => Mathf.Abs(SegmentDistance(p, new Vector2(x, top), new Vector2(x, bottom)) - radius) - 4f;
            Paint(pic, Loop(48, 46, 210, 34), Steel, 5f);
            Paint(pic, Loop(53, 80, 192, 17), Steel, 5f);
            return Save(pic, "paper_clip");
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
            ["Scalpel"] = Icon("scalpel", pic =>
            {
                // A curved blade on a long handle.
                Paint(pic, Bar(46, 214, 138, 122, 17), Teal);
                Paint(pic, Bar(132, 128, 154, 106, 11), SteelDark);
                Paint(pic, Shape(146, 92, 186, 40, 224, 24, 230, 46, 212, 84, 168, 118), Steel);
                Paint(pic, Bar(172, 90, 210, 48, 2), SteelDark, 0f);
                Paint(pic, Disc(62, 198, 6), Gold, 5f);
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
            var paperClip = PaperClip();
            var faces = Pic.Load("portraits.png");
            var calm = Array.ConvertAll(Patients, who => Portrait(faces, who.caseId, who.face, false));
            var hurt = Array.ConvertAll(Patients, who => Portrait(faces, who.caseId, who.face, true));
            var pages = new string[ComicBubbles.Length];
            var bubblePaths = new string[ComicBubbles.Length][];
            var bubbleAreas = new Rect[ComicBubbles.Length][];
            for (var i = 0; i < pages.Length; i++)
                Comic(i + 1, out pages[i], out bubblePaths[i], out bubbleAreas[i]);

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
            art.paperClip = Load(paperClip);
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
            art.comic = new ComicPage[pages.Length];
            for (var i = 0; i < pages.Length; i++)
            {
                var bubbles = new ArtPiece[bubblePaths[i].Length];
                for (var b = 0; b < bubbles.Length; b++)
                    bubbles[b] = new ArtPiece { sprite = Load(bubblePaths[i][b]), area = bubbleAreas[i][b] };
                art.comic[i] = new ComicPage { page = Load(pages[i]), bubbles = bubbles };
            }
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

## Play Mode checklist

Each item passes when it looks as written and the Console shows no red errors.

1. **Title:** there is no Play button or zipper text. Drag the zipper down: the view dives into the heart.
2. **Intro:** bubbles appear one at a time, every 2 seconds. Skip and Esc both go to the drawer.
3. **Folder:** open each of the 4 cases: photo, paper sheets, stamp and both tab buttons stay on the folder.
4. **Tools:** aim with the mouse, hit with Z, X or Space, pick tools with 1-5. A mouse click on a circle does nothing.
5. **Wrong tool:** hit a circle with another tool in hand: it says BAD and the patient is hurt.
6. **Keys:** in Settings give one tool another tool's key: the two swap. Restart: the keys are still there.

verification_exit_code: 0
