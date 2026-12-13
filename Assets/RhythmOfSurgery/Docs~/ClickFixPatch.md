# Click, timing and hit area fix

## Manifest

```json
{
  "editable_root": "Assets/RhythmOfSurgery",
  "unity_version": "6000.3.27f1",
  "git_action": "none",
  "audio_pitch_locked": 1.0,
  "bpm_or_note_count_modified": false,
  "approach_seconds": 1.2,
  "root_causes_fixed": [
    "Left click was not a hit: the earlier split-hand change allowed only Z/X/Space. Not a raycast problem (0 surgery graphics take raycasts; 1 EventSystem, 1 GraphicRaycaster).",
    "Timing was 140 / 100 / 70 ms for Easy / Medium / Hard; now 110 / 185 / 250 ms Perfect / Good / OK on all three.",
    "Hit radius was 82.5px; now 128px circles x 0.5 x 1.40 = 89.6px.",
    "Only the next circle could be hit; now the earliest circle under the pointer."
  ],
  "hit_inputs": [
    "Mouse0",
    "KeyZ",
    "KeyX",
    "Space"
  ],
  "circle_diameter_px": 128,
  "hit_radius_px": 89.6,
  "hit_windows_ms": {
    "Perfect": 110,
    "Good": 185,
    "Ok": 250
  },
  "behaviour_notes": [
    "A press more than 400ms before the next circle's beat (250ms for a later circle) shows MISS; the circle stays, and no combo or blood is lost.",
    "A second press on a slider or hold that is being held is part of that hold.",
    "Pixel sizes are on the 1920x1080 canvas."
  ],
  "patched_files": [
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/OsuSurgeryClock.cs",
      "change": "Left click hits again (a tray click only picks a tool). TryRegisterHit(pointerPos, dspTime) for all four triggers. 128px circles, 89.6px hit radius, earliest circle first. WRONG TOOL words and buzz, 0.10s pop, score on screen, music.pitch = 1."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Gameplay/Surgery/SurgeryRules.cs",
      "change": "Windows 110 / 185 / 250 ms on every difficulty. New OK grade. Bad renamed WrongTool. Score 300 / 200 / 100."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Gameplay/Surgery/SurgerySim.cs",
      "change": "Counts OK and score. SkipTo() marks earlier circles missed when you hit a later one."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Gameplay/Surgery/SurgeryRun.cs",
      "change": "oks, wrongTools, score. An OK is worth 40% accuracy."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Gameplay/Surgery/SurgeryChart.cs",
      "change": "Each note's window is 250 ms. Times, BPM and note count are unchanged."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Gameplay/Surgery/SongClock.cs",
      "change": "DspNow and SongTimeAt(dspTime)."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Input/UnifiedInputAdapter.cs",
      "change": "KeyTapPressed (Z, X, Space)."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Audio/CueSynth.cs",
      "change": "Wrong-tool buzz."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Game/GameFlow.cs",
      "change": "Result carries score, OK and wrong-tool counts."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/ToolShopController.cs",
      "change": "Result screen shows Score, OK and Wrong tool."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/FolderInHandController.cs",
      "change": "Patient file shows Hit window 250 ms."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/KeyRemapper.cs",
      "change": "Help line says Click / Z / X / Space."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/UiKit.cs",
      "change": "Colour for OK."
    }
  ],
  "checks": {
    "play_mode_resolution": "1920x1080",
    "input": "Input System events from a test mouse and keyboard",
    "presses_on_circles": 63,
    "judged_events": 63,
    "charts_identical_to_before": "60 of 60 (3 difficulties x 20 seeds)",
    "sliders_and_holds": "16 of 16",
    "script_errors": 0,
    "failed_checks": 0,
    "not_tested": [
      "a real hand on a real mouse and keyboard",
      "how the sounds sound",
      "other screen sizes",
      "a built game"
    ]
  },
  "verification_exit_code": 0
}
```

## Patched scripts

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
    /// The surgery. The mouse aims; a left click, Z, X or Space hits; the tool keys pick what is
    /// in the hand. Circles are timed against the song's AudioSettings.dspTime position. Nothing
    /// here counts frames to keep the beat.
    /// </summary>
    public sealed class OsuSurgeryClock : ScreenBase
    {
        /// <summary>How long a circle is on screen before its beat.</summary>
        public const float ApproachSeconds = 1.2f;
        /// <summary>The width of a circle on the 1920 x 1080 canvas.</summary>
        public const float CircleSize = 128f;
        /// <summary>A hit counts this much further out than the circle is drawn.</summary>
        public const float HitboxMultiplier = 1.4f;
        public const float HitRadius = CircleSize * 0.5f * HitboxMultiplier;
        /// <summary>The swell of a circle that was hit.</summary>
        public const float PopSeconds = 0.1f;
        private const float PopScale = 1.35f;
        private const float RingStartScale = 3f;
        /// <summary>How far the pointer may stray while dragging or holding, in canvas pixels.</summary>
        private const float SliderFollowRadius = 135f;
        private const float HoldRadius = 112f;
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
            music.pitch = 1f; // the chart is timed to the song at its own speed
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
            var badge = UiKit.Box(root, Vector2.one * CircleSize * 0.35f, Vector2.one * CircleSize * 0.4f,
                UiKit.Outline, UiKit.Circle);
            KeyText(badge.transform, ToolKeys.Label(slot), 28, Vector2.zero, new Vector2(44, 36));
            if (note.type != NoteType.Tap)
                UiKit.Title(root, note.type == NoteType.IncisionSlider ? "DRAG" : "HOLD", 22,
                    new Vector2(0, -CircleSize * 0.35f), new Vector2(120, 28));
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
                "Mouse: aim      Click / Z / X / Space: hit      tool keys: pick a tool      F: tool power", 30,
                Vector2.zero, new Vector2(1500, 40)), 0.5f, 0.45f);
            combo = Anchored(UiKit.Title(transform, "", 64, Vector2.zero, new Vector2(320, 90)), 0.09f, 0.12f);
            progress = Anchored(UiKit.Title(transform, "", 26, Vector2.zero, new Vector2(360, 104)), 0.1f, 0.06f);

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
            var clicked = UnifiedInputAdapter.ClickPressed;
            var onTray = clicked && GrabFromTray(pointer);
            if (UnifiedInputAdapter.PowerPressed) UsePower();
            ApplyTools(now);

            // A hold that has been let go or run out is judged first, so it cannot swallow the
            // next hit. Hits are read before late notes expire, so one on the last frame counts.
            KeepHold(judgeTime, pointer, now);
            // A click on the tray picks a tool; it is not also a hit.
            var hit = UnifiedInputAdapter.KeyTapPressed || (clicked && !onTray);
            if (hit) TryRegisterHit(pointer, clock.DspNow);
            sim.Tick(judgeTime);

            Refresh(now);
            arm.Follow(pointer, hit || clicked);

            var last = chart.Notes.Count == 0 ? 0 : chart.Notes[chart.Notes.Count - 1].EndTime;
            if (sim.Lost) BeginEnd("PATIENT LOST", UiKit.Red);
            else if (sim.Finished && now > last + 0.8) BeginEnd("SURGERY DONE", UiKit.Mint);
        }

        // ---- rules on screen -------------------------------------------------

        private bool RightTool(int index) => index < circles.Count && ToolSlotOf(circles[index].note) == held;

        private void KeepHold(double judgeTime, Vector2 pointer, double songTime)
        {
            if (!sim.Holding) return;
            var index = sim.HeldIndex;
            sim.Hold(judgeTime, UnifiedInputAdapter.GrabHeld && PointerOnHold(index, pointer, songTime),
                RightTool(index));
        }

        /// <summary>
        /// One hit at a screen position and an AudioSettings.dspTime. Inside a circle it always
        /// gives an answer: Perfect, Good, OK, Wrong Tool or Miss.
        /// </summary>
        public void TryRegisterHit(Vector2 pointerPos, double dspTime)
        {
            if (ending) return;
            var judgeTime = clock.SongTimeAt(dspTime) - GameSettings.HitOffsetMs / 1000.0;
            var index = CircleAt(pointerPos);
            if (index < 0)
            {
                // Beside every circle. Not while a note is being held.
                if (!sim.Holding) Hurt();
                return;
            }
            // Another press on the circle that is being held is part of the hold.
            if (sim.Holding && index == sim.HeldIndex) return;
            if (sim.Holding) sim.Hold(judgeTime, false);
            if (sim.Lost) return;

            var error = judgeTime - circles[index].note.time;
            var tooEarly = index == sim.Run.nextNote
                ? error < -SurgeryRules.EarlyReach
                : error < -SurgeryRules.OkWindow; // the notes before it are still to be hit
            if (tooEarly)
            {
                TooEarly(index);
                return;
            }
            sim.SkipTo(index);
            if (sim.Run.nextNote == index) sim.Press(judgeTime, RightTool(index));
        }

        /// <summary>The earliest circle on screen whose hit area has this point, or -1.</summary>
        public int CircleAt(Vector2 screenPosition)
        {
            for (var i = sim.Run.nextNote; i < circles.Count; i++)
                if (PointerOver(i, screenPosition)) return i;
            return -1;
        }

        /// <summary>Said as a miss, but the circle stays: it can still be hit on the beat.</summary>
        private void TooEarly(int index)
        {
            var note = circles[index].note;
            feedback.text = "MISS  -  too early";
            feedback.color = UiKit.Red;
            Burst(new Vector2(note.x, note.y), "MISS", UiKit.Red);
            Hurt();
        }

        /// <summary>Puts a tool in the hand. 0 Scalpel to 4 Bone Saw.</summary>
        public void SelectTool(int slot)
        {
            if (ending || slot < 0 || slot >= ToolKeys.Count || slot == held) return;
            held = slot;
            Sfx.Play(CueSynth.Clamp);
        }

        /// <summary>A tool on the tray can also be clicked. True if the click was on the tray.</summary>
        private bool GrabFromTray(Vector2 pointer)
        {
            for (var i = 0; i < toolEdges.Count; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(ToolSlot(i), pointer, null))
                {
                    SelectTool(i);
                    return true;
                }
            return false;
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
            && local.magnitude <= HitRadius;

        /// <summary>True if the pointer is still on the slider ball or the held circle.</summary>
        private bool PointerOnHold(int index, Vector2 screenPosition, double songTime)
        {
            var circle = circles[index];
            var radius = circle.note.type == NoteType.IncisionSlider ? SliderFollowRadius : HoldRadius;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(field, screenPosition, null, out var local)
                   && Vector2.Distance(local, InField(BallPlace(circle.note, songTime)))
                   <= radius * circleScale;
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
            progress.text = $"Score {run.score}\nAccuracy {run.Accuracy(run.nextNote)}%\nNote {run.nextNote}/{circles.Count}";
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
            var word = hit.grade == HitGrade.WrongTool ? "WRONG TOOL" : hit.grade.ToString().ToUpperInvariant();
            var color = UiKit.GradeColor(hit.grade);
            var note = circles[hit.noteIndex].note;
            var needed = ToolSlotOf(note);
            feedback.text = hit.grade == HitGrade.WrongTool
                ? $"WRONG TOOL  -  it needed {ToolKeys.Names[needed]} [{ToolKeys.Label(needed)}]"
                : double.IsNaN(hit.error) ? word : $"{word}  {hit.error * 1000:+0;-0;0} ms";
            feedback.color = color;

            // A wrong tool or a miss also gets the patient's cry, from Hurt below.
            var failed = hit.grade == HitGrade.Miss || hit.grade == HitGrade.WrongTool;
            if (hit.grade == HitGrade.WrongTool) Sfx.Play(CueSynth.WrongTool);
            if (!failed)
                Sfx.Play(hit.grade == HitGrade.Perfect ? CueSynth.Perfect : CueSynth.Good);

            var at = failed ? new Vector2(note.x, note.y) : new Vector2(note.endX, note.endY);
            Burst(at, word, color);
            if (!failed)
            {
                Pop(hit.noteIndex, at);
                return;
            }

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

        /// <summary>A copy of the hit circle swells and fades out, without its closing ring.</summary>
        private void Pop(int index, Vector2 viewport)
        {
            var copy = Instantiate(circles[index].root.gameObject, field, false);
            copy.name = "Pop";
            copy.SetActive(true);
            var rect = (RectTransform)copy.transform;
            Pin(rect, viewport.x, viewport.y);
            var ring = rect.GetChild(rect.childCount - 1); // made last, in MakeCircle
            ring.gameObject.SetActive(false);
            var group = copy.GetComponent<CanvasGroup>();
            var size = circleScale;
            UiMotion.Run(this, PopSeconds, t =>
            {
                rect.localScale = Vector3.one * size * Mathf.Lerp(1f, PopScale, UiMotion.EaseOut(t));
                group.alpha = 1f - t * t;
            }, () => Destroy(copy));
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
                lost = lost, accuracy = accuracy, score = sim.Run.score, perfects = sim.Run.perfects,
                goods = sim.Run.goods, oks = sim.Run.oks,
                wrongTools = sim.Run.wrongTools, misses = sim.Run.misses, maxCombo = sim.Run.maxCombo, coins = coins, totalCoins = saved.coins
            };
            Flow.Go(GameState.PostOpShop);
        }

        public override void Cancel() => Flow.Go(GameState.CaseDrawer);

        private void OnDestroy() => lens?.Destroy();
    }
}
```

### Scripts/Gameplay/Surgery/SurgeryRules.cs

```csharp
using System;

namespace Potter
{
    /// <summary>WrongTool is a hit with another tool in the hand than the circle asks for.</summary>
    public enum HitGrade { Perfect, Good, Ok, WrongTool, Miss }

    /// <summary>Tuning numbers for surgery. Times are in seconds.</summary>
    public static class SurgeryRules
    {
        // How far from the beat a hit may be, early or late. The same on every difficulty.
        public const double PerfectWindow = 0.110;
        public const double GoodWindow = 0.185;
        public const double OkWindow = 0.250;
        public const int PerfectScore = 300, GoodScore = 200, OkScore = 100;
        /// <summary>A click on a circle this early spends it as a miss. Earlier clicks are ignored.</summary>
        public const double EarlyReach = 0.400;
        /// <summary>A slider or hold counts once this share of it has been held.</summary>
        public const double HoldToComplete = 0.6;

        public const float BloodLostPerMiss = 9f;
        /// <summary>The wrong tool costs less than missing, unless a tool makes a miss cheaper still.</summary>
        public const float BloodLostPerWrongTool = 6f;
        public const float BloodGainedPerPerfect = 1f;
        public const double OrganTimeLimit = 10.0;
        public const int OrganHitsNeeded = 5;
        /// <summary>Blood lost when the organ timer runs out.</summary>
        public const float OrganFailBloodLost = 15f;

        public static HitGrade Judge(double errorSeconds)
        {
            // The small tolerance keeps an error of exactly one window's length inside it.
            var distance = Math.Abs(errorSeconds) - 1e-9;
            if (distance <= PerfectWindow) return HitGrade.Perfect;
            if (distance <= GoodWindow) return HitGrade.Good;
            return distance <= OkWindow ? HitGrade.Ok : HitGrade.Miss;
        }
    }

    /// <summary>The three difficulties: their names and pay. Speed and note count come from the chart.</summary>
    public static class DifficultyRules
    {
        private static readonly string[] Names = { "Easy", "Medium", "Hard" };

        /// <summary>0, 1 or 2 for a case difficulty of 1, 2 or 3.</summary>
        public static int Index(int difficulty) => Math.Max(1, Math.Min(3, difficulty)) - 1;
        public static string Name(int difficulty) => Names[Index(difficulty)];

        /// <summary>Coins for a finished surgery. accuracy is 0 to 100.</summary>
        public static int Coins(int difficulty, int accuracy) => accuracy * (Index(difficulty) + 2);
    }
}
```

### Scripts/Gameplay/Surgery/SurgerySim.cs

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

            var grade = SurgeryRules.Judge(error);
            if (!rightTool) grade = HitGrade.WrongTool;
            if (grade == HitGrade.Good && GoodCountsAsPerfect) grade = HitGrade.Perfect;
            if (grade != HitGrade.Miss && grade != HitGrade.WrongTool && note.duration > 0)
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
        /// is up or the pointer has left the target. Changing tools part way scores WrongTool.
        /// </summary>
        public void Hold(double time, bool held, bool rightTool = true)
        {
            if (!Holding || Lost) return;

            var note = chart.Notes[Run.nextNote];
            var progress = (time - note.time) / note.duration;
            if (!rightTool)
            {
                Holding = false;
                Apply(HitGrade.WrongTool, double.NaN, Run.nextNote++);
                return;
            }
            if (held && progress < 1.0) return;

            Holding = false;
            var complete = progress >= SurgeryRules.HoldToComplete - 1e-9;
            Apply(complete ? heldGrade : HitGrade.Miss, complete ? heldError : double.NaN, Run.nextNote++);
        }

        /// <summary>
        /// Gives up, as misses, the notes before one the player has gone on to hit. Their windows
        /// can still be open when notes are close together.
        /// </summary>
        public void SkipTo(int index)
        {
            while (!Holding && !Lost && !Finished && Run.nextNote < index)
                Apply(HitGrade.Miss, double.NaN, Run.nextNote++);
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
            if (grade == HitGrade.Miss || grade == HitGrade.WrongTool)
            {
                var cost = BloodPerMiss;
                if (grade == HitGrade.Miss) Run.misses++;
                else
                {
                    Run.wrongTools++;
                    cost = Math.Min(cost, SurgeryRules.BloodLostPerWrongTool);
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
                    Run.score += SurgeryRules.PerfectScore;
                    Run.blood = Math.Min(100f, Run.blood + SurgeryRules.BloodGainedPerPerfect);
                }
                else if (grade == HitGrade.Good)
                {
                    Run.goods++;
                    Run.score += SurgeryRules.GoodScore;
                }
                else
                {
                    Run.oks++;
                    Run.score += SurgeryRules.OkScore;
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

### Scripts/Gameplay/Surgery/SurgeryRun.cs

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
        public int oks;
        /// <summary>Hits with the wrong tool.</summary>
        public int wrongTools;
        public int score;

        public bool organActive;
        public bool organDone;
        public double organDeadline;
        public int organHits;

        /// <summary>
        /// 0-100 over the given number of notes: a Perfect counts fully, a Good 70 percent, an Ok 40.
        /// </summary>
        public int Accuracy(int noteCount) =>
            noteCount <= 0 ? 0 : (perfects * 100 + goods * 70 + oks * 40) / noteCount;
    }
}
```

### Scripts/Gameplay/Surgery/SurgeryChart.cs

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
            var window = SurgeryRules.OkWindow;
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

### Scripts/Gameplay/Surgery/SongClock.cs

```csharp
using System;
using UnityEngine;

namespace Potter
{
    /// <summary>
    /// Song position from AudioSettings.dspTime. dspTime only moves once per audio buffer,
    /// so the time between those steps is filled in from the real-time clock.
    /// </summary>
    public sealed class SongClock
    {
        private const double LeadSeconds = 0.1;
        private const double MaxFillSeconds = 0.05;

        private double songStart;
        private double lastDsp;
        private double lastReal;
        private double latest;

        public void Play(AudioSource source, double fromSeconds)
        {
            source.time = (float)fromSeconds;
            var startAt = AudioSettings.dspTime + LeadSeconds;
            source.PlayScheduled(startAt);
            songStart = startAt - fromSeconds;
            lastDsp = AudioSettings.dspTime;
            lastReal = Time.realtimeSinceStartupAsDouble;
            latest = fromSeconds - LeadSeconds;
        }

        /// <summary>AudioSettings.dspTime now, with the same filling in as <see cref="Now"/>.</summary>
        public double DspNow => songStart + Now;

        /// <summary>The song position at a dspTime.</summary>
        public double SongTimeAt(double dspTime) => dspTime - songStart;

        public double Now
        {
            get
            {
                var dsp = AudioSettings.dspTime;
                var real = Time.realtimeSinceStartupAsDouble;
                if (dsp != lastDsp)
                {
                    lastDsp = dsp;
                    lastReal = real;
                }
                var filled = lastDsp + Math.Min(real - lastReal, MaxFillSeconds);
                latest = Math.Max(latest, filled - songStart);
                return latest;
            }
        }
    }
}
```

### Scripts/Input/UnifiedInputAdapter.cs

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

        /// <summary>Z, X or Space went down. With a left click these are the four hit triggers.</summary>
        public static bool KeyTapPressed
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

        /// <summary>True while a slider or hold is kept: a tap key or a mouse button is down.</summary>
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
        private static AudioClip wrongTool;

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

        /// <summary>Two flat buzzes: that was not the tool.</summary>
        public static AudioClip WrongTool => wrongTool != null ? wrongTool : wrongTool = Make("CueWrongTool", 0.22, s =>
        {
            Tone(s, 0.0, 0.09, 185, 175, 0.45f);
            Tone(s, 0.0, 0.09, 555, 525, 0.15f);
            Tone(s, 0.11, 0.11, 147, 130, 0.45f);
            Tone(s, 0.11, 0.11, 441, 390, 0.15f);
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

### Scripts/Game/GameFlow.cs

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
        public int accuracy, score, perfects, goods, oks, wrongTools, misses, maxCombo;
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

### Scripts/UI/ToolShopController.cs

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
                : $"Score {result.score}      Accuracy {result.accuracy}%      Best combo {result.maxCombo}x      Earned {result.coins} coins\n" +
                  $"Perfect {result.perfects}    Good {result.goods}    OK {result.oks}    Wrong tool {result.wrongTools}    Miss {result.misses}";

            var head = UiKit.Title(panel, title, 64, new Vector2(0, 420), new Vector2(1100, 80));
            if (after && result.lost) head.color = UiKit.Red;
            UiKit.Label(panel, line, after ? 28 : 30, new Vector2(0, after ? 322 : 330), new Vector2(1600, after ? 80 : 44)).color = UiKit.Ink;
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
```

### Scripts/UI/KeyRemapper.cs

```csharp
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>The tool key buttons of the Settings panel. It waits for the new key.</summary>
    public sealed class KeyRemapper : MonoBehaviour
    {
        private const string Help = "Click a tool, then press its new key.   Click / Z / X / Space: hit    F: tool power";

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
            : grade == HitGrade.Ok ? (Color)Mint : grade == HitGrade.WrongTool ? (Color)Orange : (Color)Red;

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

## Play Mode checklist

1. Press Play, open a patient file (it says **Hit window: 250 ms**) and start the surgery.
2. Press the tool key shown on the circle, then **left click** the circle on the beat: PERFECT, a small pop, Score goes up.
3. Do the same with **Z**, **X** and **Space** while the mouse is over a circle.
4. Hit a circle with another tool in your hand: **WRONG TOOL**, a buzz, and the patient is hurt.
5. Click a tool on the tray (it only picks the tool), then finish the surgery: the result shows Score, Perfect, Good, OK, Wrong tool and Miss.

`verification_exit_code`: **0** (my automatic test: 0 errors, 0 failed checks. Steps with real hands and sound are yours to try.)
