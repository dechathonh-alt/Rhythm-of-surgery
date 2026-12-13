# New songs, level charts, carried tools and pitched profile

## Manifest

```json
{
  "editable_root": "Assets/RhythmOfSurgery",
  "unity_version": "6000.3.27f1",
  "git_action": "none",
  "pasted_request": "cut off inside the difficulty curve at level 4; level 4 jump_px and switch_prob are estimates",
  "tracks": {
    "BGM": {
      "file": "Slow Pocket Funk (BGM).mp3",
      "use": "menus"
    },
    "1": {
      "file": "Pocket Funk Beat (1).mp3",
      "bpm": 110,
      "patient": "Mali Srisuk"
    },
    "2": {
      "file": "High-Speed Funk (2).mp3",
      "bpm": 145,
      "patient": "Somchai Wong"
    },
    "3": {
      "file": "Slower Plaintive Alt-Rock Instrumental (3).mp3",
      "bpm": 75,
      "patient": "Anan Chaiyo"
    },
    "4": {
      "file": "Gritty Alt-Rock Cover (4).mp3",
      "bpm": 150,
      "patient": "Nok Prasert"
    }
  },
  "levels": {
    "1": {
      "nps": 1.4,
      "ar_ms": 1150,
      "jump_px": 180,
      "switch_prob": 0.2
    },
    "2": {
      "nps": 2.1,
      "ar_ms": 950,
      "jump_px": 250,
      "switch_prob": 0.35
    },
    "3": {
      "nps": 2.8,
      "ar_ms": 800,
      "jump_px": 320,
      "switch_prob": 0.5
    },
    "4": {
      "nps": 3.6,
      "ar_ms": 650,
      "jump_px": 390,
      "switch_prob": 0.65,
      "estimated": [
        "jump_px",
        "switch_prob"
      ]
    }
  },
  "patches": [
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Gameplay/Surgery/SurgeryChart.cs",
      "changes": "New chart builder: notes on the song's loud beats, level speed, circle distance and tool switching, carried tools only."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Gameplay/Surgery/SurgeryRules.cs",
      "changes": "Four levels and their numbers."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/OsuSurgeryClock.cs",
      "changes": "Level approach time; uncarried tools dimmed and cannot be picked."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/ToolShopController.cs",
      "changes": "Surgery does not start with no tool carried."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/FolderInHandController.cs",
      "changes": "Photo and name laid on the left cover in perspective."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/UI/PaperPitch.cs",
      "changes": "New: draws pictures and text on a slanted sheet."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Data/TrackListSO.cs",
      "changes": "Loudness per quarter beat; menu music."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Data/CaseFileSO.cs",
      "changes": "Levels 1 to 4."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Game/GameFlow.cs",
      "changes": "Menus play the BGM track."
    },
    {
      "file": "Assets/RhythmOfSurgery/Scripts/Editor/TrackAnalyzer.cs",
      "changes": "Measures the four level songs."
    }
  ],
  "data_changed": [
    "Assets/RhythmOfSurgery/Resources/TrackList.asset",
    "Assets/RhythmOfSurgery/ScriptableObjects/Case_Spleen.asset",
    "Assets/RhythmOfSurgery/ScriptableObjects/Case_Cardiac.asset"
  ],
  "checks": {
    "charts": "240 charts (4 levels x 20 seeds x 3 tool sets): speed, distance, switching, 0 uncarried tools",
    "played_by_test_with_two_tools": {
      "1": "84/84",
      "2": "126/126",
      "3": "168/168",
      "4": "216/216"
    },
    "folder": "4 patient files: pitched, 0 drift while tilting, 17 units inside the folder",
    "script_errors": 0,
    "failed_checks": 0,
    "not_tested": [
      "a real person playing",
      "whether circles sound on the beat",
      "other screen sizes",
      "a built game"
    ]
  },
  "verification_exit_code": 0
}
```

## Updated scripts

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

    /// <summary>
    /// The notes of one surgery. They sit on the song's beat grid, where the song itself hits
    /// hardest, as many per second as the level asks, and only for tools that are carried.
    /// </summary>
    public sealed class SurgeryChart
    {
        /// <summary>No circle is due before this many seconds of song.</summary>
        public const double FirstNoteAfter = 2.5;
        /// <summary>How long one surgery lasts.</summary>
        public const double PlaySeconds = 60.0;
        /// <summary>Two notes are never closer in time than this.</summary>
        public const double MinGapSeconds = 0.15;
        /// <summary>A slider or a hold comes about this often.</summary>
        private const double LongEverySeconds = 6.0;

        // The part of the screen circles may use. The HUD and the tool bar stay outside it.
        public const float MinX = 0.22f, MaxX = 0.78f, MinY = 0.25f, MaxY = 0.72f;

        private const float ScreenW = 1920f, ScreenH = 1080f;
        private const float MinApart = 150f;

        public IReadOnlyList<SurgeryNote> Notes { get; private set; }
        public double BeatSeconds { get; private set; }
        public double FirstBeat { get; private set; }
        public double OrganEventTime { get; private set; }
        /// <summary>How long a circle is on screen before its beat.</summary>
        public double ApproachSeconds { get; private set; }

        public static SurgeryChart Generate(Track track, int difficulty, double songSeconds, int seed,
            IReadOnlyList<string> tools)
        {
            var random = new Random(seed);
            var beat = 60.0 / Math.Max(1.0, track.bpm);
            var quarter = beat / 4;
            var nps = DifficultyRules.NotesPerSecond(difficulty);
            var level = DifficultyRules.Index(difficulty);
            // Half beats, or quarter beats where half beats would leave no room to choose.
            var step = 2.0 / beat >= nps * 1.3 ? 2 : 1;
            var gap = Math.Max(MinGapSeconds, step * quarter) - 1e-6;

            // Never before the song's first beat: some songs start with a quiet stretch.
            var first = Math.Max(0, (int)Math.Ceiling((FirstNoteAfter - track.firstBeat) / beat)) * 4;
            var startTime = track.firstBeat + first * quarter;
            var stopTime = Math.Min(songSeconds - 3.0, startTime + PlaySeconds);
            var total = (int)Math.Round(nps * (stopTime - startTime));

            var times = new List<(double time, double duration, NoteType type)>();
            var owed = 0.0; // notes the bars so far should have had and did not
            var nextLong = startTime + LongEverySeconds * 0.5;
            var slider = true;
            for (var bar = first; track.firstBeat + bar * quarter < stopTime; bar += 16)
            {
                var barStart = track.firstBeat + bar * quarter;
                owed += nps * (Math.Min(stopTime, barStart + 4 * beat) - barStart);

                // The slots of this bar, the loudest first; the beat wins a tie.
                var slots = new List<(double time, double score)>();
                for (var k = bar; k < bar + 16; k += step)
                {
                    var time = track.firstBeat + k * quarter;
                    if (time > stopTime) break;
                    var accent = track.accents != null && k >= 0 && k < track.accents.Length ? track.accents[k] : 0f;
                    var weight = k % 4 == 0 ? 0.35 : k % 2 == 0 ? 0.15 : 0.0;
                    slots.Add((time, accent + weight + random.NextDouble() * 0.05));
                }
                slots.Sort((a, b) => b.score.CompareTo(a.score));

                foreach (var slot in slots)
                {
                    if (owed < 0.5 || times.Count >= total) break;
                    var type = NoteType.Tap;
                    var duration = 0.0;
                    if (slot.time >= nextLong)
                    {
                        duration = beat * (level < 2 ? 2 : 1);
                        if (slot.time + duration <= stopTime) type = slider ? NoteType.IncisionSlider : NoteType.ClampHold;
                        else duration = 0;
                    }
                    if (!Free(times, slot.time, duration, gap)) continue;
                    times.Add((slot.time, duration, type));
                    owed -= 1;
                    if (type == NoteType.Tap) continue;
                    slider = !slider;
                    nextLong += LongEverySeconds;
                }
            }
            // Holds can leave a bar short. Fill the loudest gaps left anywhere.
            for (var pass = 0; pass < 2 && times.Count < total; pass++)
                for (var k = first; times.Count < total && track.firstBeat + k * quarter <= stopTime; k += step)
                {
                    var time = track.firstBeat + k * quarter;
                    var loud = track.accents != null && k >= 0 && k < track.accents.Length && track.accents[k] > 0.3f;
                    if ((pass == 1 || loud) && Free(times, time, 0, gap)) times.Add((time, 0, NoteType.Tap));
                }
            times.Sort((a, b) => a.time.CompareTo(b.time));

            var notes = new List<SurgeryNote>();
            var places = new List<(float x, float y)>();
            var jump = DifficultyRules.JumpPixels(difficulty);
            foreach (var (time, duration, type) in times)
            {
                var place = NextPlace(random, places, jump);
                var note = new SurgeryNote
                {
                    time = time,
                    duration = duration,
                    window = SurgeryRules.OkWindow,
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
            }

            TagTools(random, notes, tools, DifficultyRules.SwitchChance(difficulty));

            var organAt = notes.Count == 0 ? double.MaxValue
                : notes[(int)(notes.Count * (0.35 + random.NextDouble() * 0.25))].time;
            return new SurgeryChart
            {
                Notes = notes, BeatSeconds = beat, FirstBeat = track.firstBeat, OrganEventTime = organAt,
                ApproachSeconds = DifficultyRules.ApproachSeconds(difficulty)
            };
        }

        /// <summary>True if a note here keeps its distance in time from all the others.</summary>
        private static bool Free(List<(double time, double duration, NoteType type)> notes, double time,
            double duration, double gap)
        {
            foreach (var other in notes)
                if (time < other.time + other.duration + gap && other.time < time + duration + gap)
                    return false;
            return true;
        }

        /// <summary>
        /// The first circle takes the first carried tool. Each one after it asks for a different
        /// carried tool with the level's chance.
        /// </summary>
        private static void TagTools(Random random, List<SurgeryNote> notes, IReadOnlyList<string> tools, double chance)
        {
            var tool = 0;
            for (var i = 0; i < notes.Count; i++)
            {
                if (i > 0 && tools.Count > 1 && random.NextDouble() < chance)
                    tool = (tool + 1 + random.Next(tools.Count - 1)) % tools.Count;
                var note = notes[i];
                note.tool = tools.Count > 0 ? tools[tool] : ToolIds.Scalpel;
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

        /// <summary>A spot about one jump from the last circle and clear of the recent ones.</summary>
        private static (float x, float y) NextPlace(Random random, List<(float x, float y)> places, float jump)
        {
            var spot = (x: Range(random, MinX, MaxX), y: Range(random, MinY, MaxY));
            if (places.Count == 0) return spot;

            var last = places[places.Count - 1];
            var bestClear = -1f;
            var best = spot;
            for (var attempt = 0; attempt < 200; attempt++)
            {
                var angle = random.NextDouble() * Math.PI * 2;
                var reach = jump * Range(random, 0.9f, 1.1f);
                spot = (last.x + (float)Math.Cos(angle) * reach / ScreenW, last.y + (float)Math.Sin(angle) * reach / ScreenH);
                if (spot.x < MinX || spot.x > MaxX || spot.y < MinY || spot.y > MaxY) continue;

                var clear = float.MaxValue;
                for (var i = Math.Max(0, places.Count - 3); i < places.Count; i++)
                    clear = Math.Min(clear, Distance(spot, places[i]));
                if (clear >= MinApart) return spot;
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

    /// <summary>The four levels: names, pay and how their charts are built.</summary>
    public static class DifficultyRules
    {
        private static readonly string[] Names = { "Easy", "Medium", "Hard", "Very Hard" };

        /// <summary>0, 1 or 2 for a case difficulty of 1, 2 or 3.</summary>
        public static int Index(int difficulty) => Math.Max(1, Math.Min(4, difficulty)) - 1;
        public static string Name(int difficulty) => Names[Index(difficulty)];

        /// <summary>Coins for a finished surgery. accuracy is 0 to 100.</summary>
        // Levels 1 to 4. Notes per second of play, seconds a circle is on screen before its beat,
        // pixels from one circle to the next, and the chance the next circle asks for another tool.
        private static readonly double[] Nps = { 1.4, 2.1, 2.8, 3.6 };
        private static readonly double[] Approach = { 1.15, 0.95, 0.80, 0.65 };
        private static readonly float[] Jump = { 180f, 250f, 320f, 390f };
        private static readonly double[] Switch = { 0.20, 0.35, 0.50, 0.65 };

        public static double NotesPerSecond(int difficulty) => Nps[Index(difficulty)];
        public static double ApproachSeconds(int difficulty) => Approach[Index(difficulty)];
        public static float JumpPixels(int difficulty) => Jump[Index(difficulty)];
        public static double SwitchChance(int difficulty) => Switch[Index(difficulty)];

        public static int Coins(int difficulty, int accuracy) => accuracy * (Index(difficulty) + 2);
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
    /// The surgery. The mouse aims; a left click, Z, X or Space hits; the tool keys pick what is
    /// in the hand. Circles are timed against the song's AudioSettings.dspTime position. Nothing
    /// here counts frames to keep the beat.
    /// </summary>
    public sealed class OsuSurgeryClock : ScreenBase
    {
        /// <summary>How long a circle is on screen before its beat.</summary>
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
        private readonly List<string> carried = new List<string>();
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
            belt = ToolBelt.FromSave();
            carried.Clear();
            foreach (var id in ToolKeys.Ids)
                if (belt.SlotOf(id) >= 0) carried.Add(id);
            // The first carried tool starts in the hand; with none there is only the Scalpel.
            held = Mathf.Max(0, Array.IndexOf(ToolKeys.Ids, carried.Count > 0 ? carried[0] : ToolKeys.Ids[0]));
            chart = SurgeryChart.Generate(track, file.difficulty, track.clip.length, seed, carried);
            sim = new SurgerySim(chart, new SurgeryRun());
            sim.Judged += ShowHit;
            sim.HoldStarted += ShowHoldStart;
            sim.OrganFailed += ShowOrganFailed;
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

        /// <summary>The ids of the tools brought into this surgery, in tool-key order.</summary>
        public IReadOnlyList<string> Carried => carried;
        public float ApproachSeconds => (float)chart.ApproachSeconds;

        private bool IsCarried(int slot) => carried.Contains(ToolKeys.Ids[slot]);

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

            // All five tools are on the tray. Only a carried one can be picked; the rest are dimmed.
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
                if (!IsCarried(i)) edge.gameObject.AddComponent<CanvasGroup>().alpha = 0.35f;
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
            if (ending || slot < 0 || slot >= ToolKeys.Count || slot == held || !IsCarried(slot)) return;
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
                toolStates[i].text = slot < 0 ? "not carried" : asked ? "NEXT" : i == held ? "IN HAND" : state;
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

            hud.Tick(songTime, run.blood, run.misses + run.wrongTools);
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
            hud.Tick(clock.Now, sim.Run.blood, sim.Run.misses + sim.Run.wrongTools);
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

        public override void Confirm()
        {
            if (!after && SaveStore.Read().equippedTools.Count == 0)
            {
                message.text = "Carry at least one tool.";
                Sfx.Play(CueSynth.Clamp);
                return;
            }
            Flow.Go(after ? GameState.CaseDrawer : GameState.SurgeryOsu);
        }

        public override void Cancel() => Flow.Go(after ? GameState.TitleHeart : GameState.FolderInHand);
    }
}
```

### Scripts/UI/FolderInHandController.cs

```csharp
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
```

### Scripts/UI/PaperPitch.cs

```csharp
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>
    /// Draws a picture or a line of text as if it lay on a sheet of paper seen in perspective.
    /// The sheet is a flat rect; its four corners are moved to where the drawn paper has them,
    /// and everything inside follows.
    /// </summary>
    public sealed class PaperPitch : BaseMeshEffect
    {
        /// <summary>A shape is cut into this many pieces each way, so it bends without creases.</summary>
        private const int Cuts = 8;

        private RectTransform sheet;
        private Perspective map;

        /// <summary>A perspective map from the unit square to four points.</summary>
        public struct Perspective
        {
            private float a, b, c, d, e, f, g, h;

            /// <summary>Corners: bottom left, bottom right, top right, top left.</summary>
            public static Perspective To(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3)
            {
                var one = p1 - p2;
                var two = p3 - p2;
                var sum = p0 - p1 + p2 - p3;
                var det = one.x * two.y - two.x * one.y;
                var m = new Perspective();
                m.g = (sum.x * two.y - two.x * sum.y) / det;
                m.h = (one.x * sum.y - sum.x * one.y) / det;
                m.a = p1.x - p0.x + m.g * p1.x;
                m.b = p3.x - p0.x + m.h * p3.x;
                m.c = p0.x;
                m.d = p1.y - p0.y + m.g * p1.y;
                m.e = p3.y - p0.y + m.h * p3.y;
                m.f = p0.y;
                return m;
            }

            public Vector2 Point(float u, float v)
            {
                var w = g * u + h * v + 1f;
                return new Vector2((a * u + b * v + c) / w, (d * u + e * v + f) / w);
            }
        }

        /// <summary>Lays every picture and text under <paramref name="root"/> on the sheet.</summary>
        public static void LayOn(RectTransform root, RectTransform sheet, Perspective map)
        {
            foreach (var graphic in root.GetComponentsInChildren<Graphic>(true))
            {
                var pitch = graphic.gameObject.AddComponent<PaperPitch>();
                pitch.sheet = sheet;
                pitch.map = map;
                graphic.SetVerticesDirty();
            }
        }

        /// <summary>Where a point of the flat sheet is drawn, both in the sheet's own units.</summary>
        public Vector2 Drawn(Vector2 flat)
        {
            var area = sheet.rect;
            return map.Point((flat.x - area.xMin) / area.width, (flat.y - area.yMin) / area.height);
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || sheet == null) return;

            // Pictures and legacy text are both made of four-cornered pieces.
            var corners = new List<UIVertex>(vh.currentVertCount);
            var vertex = new UIVertex();
            for (var i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref vertex, i);
                corners.Add(vertex);
            }

            vh.Clear();
            for (var q = 0; q + 3 < corners.Count; q += 4)
            {
                var start = vh.currentVertCount;
                for (var y = 0; y <= Cuts; y++)
                for (var x = 0; x <= Cuts; x++)
                {
                    var u = (float)x / Cuts;
                    var v = (float)y / Cuts;
                    var point = Mix(Mix(corners[q], corners[q + 1], u), Mix(corners[q + 3], corners[q + 2], u), v);
                    var flat = sheet.InverseTransformPoint(transform.TransformPoint(point.position));
                    point.position = transform.InverseTransformPoint(sheet.TransformPoint(Drawn(flat)));
                    vh.AddVert(point);
                }
                for (var y = 0; y < Cuts; y++)
                for (var x = 0; x < Cuts; x++)
                {
                    var at = start + y * (Cuts + 1) + x;
                    vh.AddTriangle(at, at + Cuts + 1, at + Cuts + 2);
                    vh.AddTriangle(at + Cuts + 2, at + 1, at);
                }
            }
        }

        private static UIVertex Mix(UIVertex from, UIVertex to, float t)
        {
            var mixed = from;
            mixed.position = Vector3.Lerp(from.position, to.position, t);
            mixed.uv0 = Vector4.Lerp(from.uv0, to.uv0, t);
            mixed.color = Color32.Lerp(from.color, to.color, t);
            return mixed;
        }
    }
}
```

### Scripts/Data/TrackListSO.cs

```csharp
using System;
using UnityEngine;

namespace Potter
{
    [Serializable]
    public struct Track
    {
        public string title;
        /// <summary>Easy, Medium or Hard.</summary>
        public string difficulty;
        public AudioClip clip;
        public double bpm;
        /// <summary>Seconds from the start of the clip to the first beat.</summary>
        public double firstBeat;
        /// <summary>How hard the song hits on each quarter beat from the first one, 0 to 1.</summary>
        public float[] accents;
    }

    /// <summary>One song for each level, 1 to 4, and the music of the menus.</summary>
    public sealed class TrackListSO : ScriptableObject
    {
        public Track[] tracks;
        public AudioClip menu;

        public static TrackListSO Load() => Resources.Load<TrackListSO>("TrackList");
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
        [Range(1, 4)] public int difficulty = 1;

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(caseId)) caseId = name;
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

        /// <summary>The menu music loops behind every screen but the surgery.</summary>
        private void PlayMenuMusic()
        {
            var tracks = TrackListSO.Load();
            if (tracks == null || tracks.menu == null) return;
            var clip = tracks.menu;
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

### Scripts/Editor/TrackAnalyzer.cs

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Potter
{
    /// <summary>
    /// Measures tempo, first beat and the strength of every quarter beat of the four level songs
    /// from their decoded samples and writes Resources/TrackList.asset. Run it again after
    /// replacing a song.
    /// </summary>
    public static class TrackAnalyzer
    {
        private const string MusicFolder = "Assets/RhythmOfSurgery/Audio/Music/";
        private const string AssetPath = "Assets/RhythmOfSurgery/Resources/TrackList.asset";
        private const int Window = 1024;
        private const double HopSeconds = 0.005;
        private const double MinBpm = 70, MaxBpm = 200;

        private const string MenuFile = "Slow Pocket Funk (BGM)";
        private static readonly string[] Files =
        {
            "Pocket Funk Beat (1)", "High-Speed Funk (2)", "Slower Plaintive Alt-Rock Instrumental (3)",
            "Gritty Alt-Rock Cover (4)"
        };
        private static readonly string[] Titles = { "Pocket Funk Beat", "High-Speed Funk", "Plaintive Alt-Rock", "Gritty Alt-Rock" };
        // One grid can be counted at several tempos (72.5 and 145 share every note), so each
        // song is counted in the range its name and difficulty stand for.
        private static readonly double[] SlowestBpm = { 100, 130, 70, 70 };
        private static readonly double[] FastestBpm = { 130, 180, 130, 180 };

        public static string LastReport { get; private set; }

        private struct Onset
        {
            public double time;
            public double strength;
            public double low;
        }

        private sealed class Envelope
        {
            public double[] flux, low, times;
        }

        [MenuItem("Potter/Analyze Tracks")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[TrackAnalyzer] Leave play mode first.");
                return;
            }

            var report = new StringBuilder();
            var bias = MeasureBias(44100);
            report.AppendLine($"detector bias on synthetic hits: {bias * 1000:0.0} ms (removed)");

            var tracks = new Track[Titles.Length];
            for (var i = 0; i < Titles.Length; i++)
            {
                var path = MusicFolder + Files[i] + ".mp3";
                // Encode with the final format first, so the measured samples are the ones played.
                SetImport(path, AudioClipLoadType.DecompressOnLoad);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) throw new InvalidOperationException("No clip at " + path);
                var mono = ReadMono(clip);
                var rate = clip.frequency;
                var length = (double)mono.Length / rate;

                report.AppendLine($"== level {i + 1}: {Files[i]}  length {length:0.00} s, {rate} Hz");
                double bpm, firstBeat;
                List<Onset> onsets;
                Analyze(mono, rate, bias, SlowestBpm[i], FastestBpm[i], report, out bpm, out firstBeat, out onsets);

                SetImport(path, AudioClipLoadType.CompressedInMemory);
                tracks[i] = new Track
                {
                    title = Titles[i],
                    difficulty = DifficultyRules.Name(i + 1),
                    clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path),
                    bpm = bpm,
                    firstBeat = firstBeat,
                    accents = Accents(onsets, bpm, firstBeat, length)
                };
            }

            var list = AssetDatabase.LoadAssetAtPath<TrackListSO>(AssetPath);
            if (list == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/RhythmOfSurgery/Resources"))
                    AssetDatabase.CreateFolder("Assets/RhythmOfSurgery", "Resources");
                list = ScriptableObject.CreateInstance<TrackListSO>();
                AssetDatabase.CreateAsset(list, AssetPath);
            }
            list.tracks = tracks;
            SetImport(MusicFolder + MenuFile + ".mp3", AudioClipLoadType.CompressedInMemory);
            list.menu = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicFolder + MenuFile + ".mp3");
            EditorUtility.SetDirty(list);
            AssetDatabase.SaveAssetIfDirty(list);

            LastReport = report.ToString();
            Debug.Log("[TrackAnalyzer]\n" + LastReport);
        }

        /// <summary>The strongest onset near each quarter beat, against the song's loud ones.</summary>
        private static float[] Accents(List<Onset> onsets, double bpm, double firstBeat, double length)
        {
            var quarter = 15.0 / bpm;
            var loud = onsets.Select(o => o.strength).OrderBy(v => v).ElementAt((int)(onsets.Count * 0.9));
            var accents = new float[(int)((length - firstBeat) / quarter) + 1];
            foreach (var onset in onsets)
            {
                var slot = (int)Math.Round((onset.time - firstBeat) / quarter);
                if (slot < 0 || slot >= accents.Length || Math.Abs(onset.time - firstBeat - slot * quarter) > 0.04) continue;
                accents[slot] = Mathf.Max(accents[slot], Mathf.Clamp01((float)(onset.strength / loud)));
            }
            return accents;
        }

        private static void SetImport(string path, AudioClipLoadType loadType)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) throw new InvalidOperationException("No audio importer for " + path);
            importer.forceToMono = false;
            importer.loadInBackground = false;
            var settings = importer.defaultSampleSettings;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = true;
            settings.loadType = loadType;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        private static float[] ReadMono(AudioClip clip)
        {
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            var data = new float[clip.samples * clip.channels];
            if (!clip.GetData(data, 0)) throw new InvalidOperationException("Could not read " + clip.name);
            var mono = new float[clip.samples];
            var channels = clip.channels;
            for (var i = 0; i < mono.Length; i++)
            {
                var sum = 0f;
                for (var c = 0; c < channels; c++) sum += data[i * channels + c];
                mono[i] = sum / channels;
            }
            if (!mono.Any(v => Mathf.Abs(v) > 0.001f))
                throw new InvalidOperationException("Samples of " + clip.name + " are silent; the clip did not load.");
            return mono;
        }

        // ---- onset envelope -------------------------------------------------

        /// <summary>Spectral flux: how much louder each frequency got since the frame before.</summary>
        private static Envelope Flux(float[] mono, int rate, double bias)
        {
            var hop = (int)Math.Round(rate * HopSeconds);
            var frames = (mono.Length - Window) / hop + 1;
            var envelope = new Envelope { flux = new double[frames], low = new double[frames], times = new double[frames] };
            var window = new double[Window];
            for (var i = 0; i < Window; i++) window[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / Window);
            var re = new double[Window];
            var im = new double[Window];
            var previous = new double[Window / 2];
            var lowBins = (int)Math.Ceiling(180.0 * Window / rate);

            for (var f = 0; f < frames; f++)
            {
                for (var i = 0; i < Window; i++)
                {
                    re[i] = mono[f * hop + i] * window[i];
                    im[i] = 0;
                }
                Fft(re, im);
                for (var k = 1; k < Window / 2; k++)
                {
                    var magnitude = Math.Log(1 + Math.Sqrt(re[k] * re[k] + im[k] * im[k]));
                    var rise = f == 0 ? 0 : Math.Max(0, magnitude - previous[k]);
                    previous[k] = magnitude;
                    envelope.flux[f] += rise;
                    if (k <= lowBins) envelope.low[f] += rise;
                }
                envelope.times[f] = (double)(f * hop + Window / 2) / rate - bias;
            }
            return envelope;
        }

        private static void Fft(double[] re, double[] im)
        {
            var n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                var bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i >= j) continue;
                var t = re[i]; re[i] = re[j]; re[j] = t;
                t = im[i]; im[i] = im[j]; im[j] = t;
            }
            for (var size = 2; size <= n; size <<= 1)
            {
                var angle = -2 * Math.PI / size;
                var stepRe = Math.Cos(angle);
                var stepIm = Math.Sin(angle);
                for (var start = 0; start < n; start += size)
                {
                    double wr = 1, wi = 0;
                    for (var k = 0; k < size / 2; k++)
                    {
                        var a = start + k;
                        var b = a + size / 2;
                        var xr = re[b] * wr - im[b] * wi;
                        var xi = re[b] * wi + im[b] * wr;
                        re[b] = re[a] - xr;
                        im[b] = im[a] - xi;
                        re[a] += xr;
                        im[a] += xi;
                        var next = wr * stepRe - wi * stepIm;
                        wi = wr * stepIm + wi * stepRe;
                        wr = next;
                    }
                }
            }
        }

        /// <summary>Envelope minus its local average, so steady noise does not count.</summary>
        private static double[] Peaks(double[] flux)
        {
            const int reach = 20; // 100 ms
            var sums = new double[flux.Length + 1];
            for (var i = 0; i < flux.Length; i++) sums[i + 1] = sums[i] + flux[i];
            var result = new double[flux.Length];
            for (var i = 0; i < flux.Length; i++)
            {
                var from = Math.Max(0, i - reach);
                var to = Math.Min(flux.Length, i + reach + 1);
                result[i] = Math.Max(0, flux[i] - (sums[to] - sums[from]) / (to - from));
            }
            return result;
        }

        private static List<Onset> Onsets(Envelope envelope, double[] peaks)
        {
            var positive = peaks.Where(v => v > 0).ToArray();
            var mean = positive.Average();
            var deviation = Math.Sqrt(positive.Average(v => (v - mean) * (v - mean)));
            var threshold = mean + deviation;
            var onsets = new List<Onset>();
            const int reach = 8; // one onset per 40 ms at most
            for (var i = 1; i < peaks.Length - 1; i++)
            {
                if (peaks[i] < threshold) continue;
                var isPeak = true;
                for (var j = Math.Max(0, i - reach); j <= Math.Min(peaks.Length - 1, i + reach) && isPeak; j++)
                    if (peaks[j] > peaks[i] || (peaks[j] == peaks[i] && j < i)) isPeak = false;
                if (!isPeak) continue;

                var curve = peaks[i - 1] - 2 * peaks[i] + peaks[i + 1];
                var shift = curve < 0 ? 0.5 * (peaks[i - 1] - peaks[i + 1]) / curve : 0;
                var low = 0.0;
                for (var j = Math.Max(0, i - 3); j <= Math.Min(peaks.Length - 1, i + 3); j++)
                    low = Math.Max(low, envelope.low[j]);
                onsets.Add(new Onset
                {
                    time = envelope.times[i] + shift * (envelope.times[1] - envelope.times[0]),
                    strength = peaks[i],
                    low = low
                });
            }
            return onsets;
        }

        private static double MeasureBias(int rate)
        {
            var samples = new float[rate * 20];
            var random = new System.Random(5);
            var truth = new List<double>();
            for (var t = 0.5; t < 19.5; t += 0.4371)
            {
                truth.Add(t);
                var start = (int)Math.Round(t * rate);
                for (var i = 0; i < rate / 20; i++)
                {
                    var seconds = (double)i / rate;
                    samples[start + i] += (float)(Math.Sin(2 * Math.PI * 70 * seconds) * Math.Exp(-seconds * 60) * 0.5
                                                  + (random.NextDouble() * 2 - 1) * Math.Exp(-seconds * 250) * 0.4);
                }
            }
            var envelope = Flux(samples, rate, 0);
            var onsets = Onsets(envelope, Peaks(envelope.flux));
            var errors = new List<double>();
            foreach (var time in truth)
            {
                var near = onsets.Where(o => Math.Abs(o.time - time) < 0.04).ToList();
                if (near.Count > 0) errors.Add(near.OrderByDescending(o => o.strength).First().time - time);
            }
            return Median(errors);
        }

        // ---- tempo and phase ------------------------------------------------

        private static void Analyze(float[] mono, int rate, double bias, double slowest, double fastest,
            StringBuilder report, out double bpm, out double firstBeat, out List<Onset> onsets)
        {
            var envelope = Flux(mono, rate, bias);
            var peaks = Peaks(envelope.flux);
            onsets = Onsets(envelope, peaks);
            var hop = envelope.times[1] - envelope.times[0];

            // 1. Coarse tempo from the autocorrelation of the onset envelope.
            var scores = new List<KeyValuePair<double, double>>();
            var shortest = (int)(60.0 / MaxBpm / hop);
            var longest = (int)Math.Ceiling(60.0 / MinBpm / hop);
            var correlation = new double[longest * 4 + 3];
            for (var lag = 1; lag < correlation.Length; lag++)
            {
                var sum = 0.0;
                for (var i = lag; i < peaks.Length; i++) sum += peaks[i] * peaks[i - lag];
                correlation[lag] = sum / (peaks.Length - lag);
            }
            for (var lag = shortest; lag <= longest; lag++)
            {
                if (correlation[lag] < correlation[lag - 1] || correlation[lag] < correlation[lag + 1]) continue;
                var candidate = 60.0 / (lag * hop);
                var score = correlation[lag]
                            + 0.5 * Math.Max(correlation[2 * lag - 1], Math.Max(correlation[2 * lag], correlation[2 * lag + 1]))
                            + 0.25 * Math.Max(correlation[4 * lag - 2], Math.Max(correlation[4 * lag - 1], correlation[4 * lag]));
                var octaves = Math.Log(candidate / 110.0, 2.0);
                scores.Add(new KeyValuePair<double, double>(candidate, score * Math.Exp(-0.5 * octaves * octaves / 0.49)));
            }
            scores = scores.OrderByDescending(s => s.Value).ToList();
            report.AppendLine("tempo candidates: " + string.Join(", ",
                scores.Take(4).Select(s => $"{s.Key:0.0} ({s.Value / scores[0].Value:0.00})")));

            // 2. The steady pulse that the whole song keeps (eighth, triplet or sixteenth notes).
            var pulse = 0.0;
            var bestPower = -1.0;
            for (var trial = 140.0; trial <= 480.0; trial += 0.02)
            {
                var power = Power(onsets, trial / 60.0);
                if (power > bestPower)
                {
                    bestPower = power;
                    pulse = trial;
                }
            }

            // The tempo is that pulse divided by 2, 3 or 4. Choose the grouping whose bar of
            // four beats, and two bars, repeat most like themselves.
            var best = 0.0;
            var bestRepeat = -1.0;
            var total = peaks.Sum(v => v * v) / peaks.Length;
            var options = new StringBuilder($"steady pulse {pulse:0.00}/min (R {bestPower / onsets.Sum(o => o.strength):0.00});");
            for (var k = 2; k <= 4; k++)
            {
                var trial = pulse / k;
                if (trial < MinBpm || trial > MaxBpm) continue;
                var oneBar = Repeat(peaks, 4 * 60.0 / trial / hop) / total;
                var twoBars = Repeat(peaks, 8 * 60.0 / trial / hop) / total;
                var repeat = 0.5 * (oneBar + twoBars);
                options.Append($"  {trial:0.00} BPM: bar {oneBar:0.00}, two bars {twoBars:0.00}");
                if (trial >= slowest - 0.5 && trial <= fastest + 0.5 && repeat > bestRepeat)
                {
                    bestRepeat = repeat;
                    best = trial;
                }
            }
            if (best <= 0) best = scores[0].Key;
            report.AppendLine(options.ToString());

            // 3. Grid of half beats: best starting phase, then a least-squares fit of the onsets near it.
            var half = 30.0 / best;
            var phase = 0.0;
            var bestFit = -1.0;
            for (var trial = 0.0; trial < half; trial += 0.001)
            {
                var fit = 0.0;
                foreach (var o in onsets)
                {
                    var d = Offset(o.time, trial, half) / 0.012;
                    fit += o.strength * Math.Exp(-0.5 * d * d);
                }
                if (fit > bestFit)
                {
                    bestFit = fit;
                    phase = trial;
                }
            }
            foreach (var tolerance in new[] { 0.045, 0.035, 0.028, 0.025, 0.025 })
            {
                double sw = 0, sk = 0, st = 0, skk = 0, skt = 0;
                foreach (var o in onsets)
                {
                    var k = Math.Round((o.time - phase) / half);
                    if (Math.Abs(o.time - phase - k * half) > tolerance) continue;
                    var w = o.strength;
                    sw += w;
                    sk += w * k;
                    st += w * o.time;
                    skk += w * k * k;
                    skt += w * k * o.time;
                }
                var divisor = sw * skk - sk * sk;
                if (divisor <= 0) break;
                half = (sw * skt - sk * st) / divisor;
                phase = (st - half * sk) / sw;
            }
            var beat = half * 2;
            bpm = Math.Round(60.0 / beat, 3);
            beat = 60.0 / bpm;
            half = beat / 2;

            // 4. Which of the two half-beat phases carries the kick is the beat.
            var onPhase = LowNear(envelope, phase, beat);
            var offPhase = LowNear(envelope, phase + half, beat);
            if (offPhase > onPhase) phase += half;
            report.AppendLine($"kick-band weight on beat vs off beat: {Math.Max(onPhase, offPhase):0.000} vs {Math.Min(onPhase, offPhase):0.000}");

            phase %= beat;
            if (phase < 0) phase += beat;
            var sorted = onsets.Select(o => o.strength).OrderBy(v => v).ToList();
            var audible = sorted[sorted.Count / 4];
            var start = onsets.First(o => o.strength >= audible).time;
            firstBeat = phase;
            while (firstBeat < start - 0.05) firstBeat += beat;
            firstBeat = Math.Round(firstBeat, 4);

            report.AppendLine($"bpm {bpm:0.000}   beat {beat * 1000:0.00} ms   firstBeat {firstBeat:0.0000} s (music starts {start:0.000} s)");
            Verify(onsets, bpm, firstBeat, (double)mono.Length / rate, report);
            SectionTempos(onsets, (double)mono.Length / rate, report);
        }

        /// <summary>
        /// The pulse rate of each 20 s section on its own (per minute, up to eighth-note rates).
        /// R near 1 means every onset falls on that pulse; below about 0.3 means no clear pulse.
        /// </summary>
        private static void SectionTempos(List<Onset> onsets, double length, StringBuilder report)
        {
            var text = new StringBuilder("strongest pulse per 20 s section (pulses/min, R):");
            for (var from = 0.0; from + 10 < length; from += 20)
            {
                var part = onsets.Where(o => o.time >= from && o.time < from + 20).ToList();
                if (part.Count < 8)
                {
                    text.Append($"  {from:0}s -");
                    continue;
                }
                var total = part.Sum(o => o.strength);
                var rates = new List<KeyValuePair<double, double>>();
                for (var rate = 70.0; rate <= 480.0; rate += 0.1)
                    rates.Add(new KeyValuePair<double, double>(rate, Power(part, rate / 60.0) / total));
                var first = rates.OrderByDescending(r => r.Value).First();
                var second = rates.Where(r => Math.Abs(r.Key - first.Key) > 8).OrderByDescending(r => r.Value).First();
                text.Append($"  {from:0}s {first.Key:0.0} ({first.Value:0.00}) / {second.Key:0.0} ({second.Value:0.00})");
            }
            report.AppendLine(text.ToString());
        }

        /// <summary>How alike the envelope is to itself this many frames later.</summary>
        private static double Repeat(double[] peaks, double lag)
        {
            var top = 0.0;
            for (var l = (int)Math.Round(lag) - 3; l <= (int)Math.Round(lag) + 3; l++)
            {
                var sum = 0.0;
                for (var i = l; i < peaks.Length; i++) sum += peaks[i] * peaks[i - l];
                top = Math.Max(top, sum / (peaks.Length - l));
            }
            return top;
        }

        private static double Power(List<Onset> onsets, double hz)
        {
            double re = 0, im = 0;
            foreach (var o in onsets)
            {
                var angle = 2 * Math.PI * hz * o.time;
                re += o.strength * Math.Cos(angle);
                im += o.strength * Math.Sin(angle);
            }
            return Math.Sqrt(re * re + im * im);
        }

        private static double Offset(double time, double phase, double period) =>
            time - phase - Math.Round((time - phase) / period) * period;

        private static double LowNear(Envelope envelope, double phase, double beat)
        {
            var hop = envelope.times[1] - envelope.times[0];
            var sum = 0.0;
            var count = 0;
            var first = phase - Math.Floor((phase - envelope.times[0]) / beat) * beat;
            for (var t = first; t < envelope.times[envelope.times.Length - 1]; t += beat)
            {
                var centre = (int)Math.Round((t - envelope.times[0]) / hop);
                var top = 0.0;
                for (var i = Math.Max(0, centre - 5); i <= Math.Min(envelope.low.Length - 1, centre + 5); i++)
                    top = Math.Max(top, envelope.low[i]);
                sum += top;
                count++;
            }
            return count == 0 ? 0 : sum / count;
        }

        // ---- verification ---------------------------------------------------

        private static void Verify(List<Onset> onsets, double bpm, double firstBeat, double length, StringBuilder report)
        {
            var beat = 60.0 / bpm;
            var cut = onsets.Select(o => o.strength).OrderBy(v => v).ElementAt((int)(onsets.Count * 0.6));
            var strong = onsets.Where(o => o.strength >= cut).ToList();

            Func<double, double> share = period =>
                strong.Count(o => Math.Abs(Offset(o.time, firstBeat, period)) <= 0.030) / (double)strong.Count;
            Func<double, double> chance = period => Math.Min(1.0, 0.060 / period);
            report.AppendLine($"strong onsets: {strong.Count}. Within 30 ms of  beat {share(beat):P0} (chance {chance(beat):P0}), " +
                              $"half beat {share(beat / 2):P0} (chance {chance(beat / 2):P0}), " +
                              $"quarter beat {share(beat / 4):P0} (chance {chance(beat / 4):P0}), " +
                              $"third of beat {share(beat / 3):P0} (chance {chance(beat / 3):P0})");

            var on = strong.Where(o => Math.Abs(Offset(o.time, firstBeat, beat / 2)) <= 0.060).ToList();
            var thirds = new string[3];
            for (var i = 0; i < 3; i++)
            {
                var part = on.Where(o => o.time >= length * i / 3 && o.time < length * (i + 1) / 3).ToList();
                thirds[i] = part.Count == 0 ? "none"
                    : $"{Median(part.Select(o => Offset(o.time, firstBeat, beat / 2))) * 1000:+0.0;-0.0} ms (n={part.Count})";
            }
            report.AppendLine($"median offset to half-beat grid: start {thirds[0]}, middle {thirds[1]}, end {thirds[2]}");

            var windows = new StringBuilder();
            for (var from = 0.0; from < length; from += 10)
            {
                var part = on.Where(o => o.time >= from && o.time < from + 10).ToList();
                var all = strong.Count(o => o.time >= from && o.time < from + 10);
                if (part.Count < 3) windows.Append($" {from:0}s:-");
                else
                    windows.Append($" {from:0}s:{Median(part.Select(o => Offset(o.time, firstBeat, beat / 2))) * 1000:+0;-0;0}" +
                                   $"({100.0 * part.Count(o => Math.Abs(Offset(o.time, firstBeat, beat / 2)) <= 0.030) / all:0}%)");
            }
            report.AppendLine("10 s windows, median ms (share within 30 ms):" + windows);
        }

        private static double Median(IEnumerable<double> values)
        {
            var list = values.OrderBy(v => v).ToList();
            if (list.Count == 0) return 0;
            return list.Count % 2 == 1 ? list[list.Count / 2] : 0.5 * (list[list.Count / 2 - 1] + list[list.Count / 2]);
        }
    }
}
```

## Play Mode checklist

1. Menus play the BGM song. Open each patient file: the level, song and beat match, and the photo and name lie on the slant of the folder.
2. In Prepare Tools keep only two tools, then start: every circle asks for one of those two, and the other three are dimmed on the tray.
3. Take all tools out and press Start Surgery: it says **Carry at least one tool.**
4. Play levels 3 and 4 and listen: circles should land on the beat. Their songs start quietly, so the first circle comes after about 6 seconds.
5. Finish a surgery: the result screen shows and the menu music comes back.

`verification_exit_code`: **0** (my automatic test: 0 errors, 0 failed checks. Playing by hand and listening are yours to try.)
