# Heart line and patient file

## Manifest

```json
{
  "editable_root": "Assets/RhythmOfSurgery",
  "unity_version": "6000.3.27f1",
  "git_action": "none",
  "untouched_systems": [
    "PortraitPostIt (patient photo)",
    "TitleHeart",
    "IntroCutscene",
    "CaseDrawer",
    "ToolPrep",
    "OsuHitDetector (hit, timing and score code)"
  ],
  "patches": [
    {
      "screen": "SurgeryOsu",
      "file": "Assets/RhythmOfSurgery/Scripts/UI/SurgeryMonitors.cs",
      "changes": "Removed blood bar, BLOOD label, blood ml, anesthesia and BPM text. Line only. Each miss or wrong tool: +14 bpm, QRS x1.12, +1.8px jitter, 0.15s #FF0000 flash. Colour follows health #00FF66 to #FF1E1E. Flat at 0%."
    },
    {
      "screen": "SurgeryOsu",
      "file": "Assets/RhythmOfSurgery/Scripts/UI/OsuSurgeryClock.cs",
      "changes": "Only the two calls that feed the monitor."
    },
    {
      "screen": "FolderInHand",
      "file": "Assets/RhythmOfSurgery/Scripts/UI/FolderInHandController.cs",
      "changes": "Name, age and operation raised 48 with no card or frame. Back and Prepare Tools are tilted sticky notes with tape, 2px #00000047 shadow and 6px hover lift in 0.12s."
    }
  ],
  "limits": {
    "max_bpm": 220,
    "max_amplitude": 2.0,
    "max_jitter_px": 12
  },
  "behaviour_notes": [
    "The 'PATIENT PROFILE' title is removed: raised by 48 it would have covered the photo.",
    "Faster, taller and shakier stays until the surgery ends; the colour follows health, so it can turn back towards green.",
    "After the first miss the peaks no longer land on the song's beat.",
    "A click beside a circle or a too-early press is not a miss, so it only makes the line jump.",
    "Some tool descriptions still say 'blood'; it is the same health the line shows."
  ],
  "checks": {
    "play_mode_resolution": "1920x1080",
    "profile_and_notes_drift_px": 0.0,
    "nearest_item_to_folder_edge": 19.0,
    "note_clicks": "Back and Prepare Tools with a test mouse",
    "ecg": "drawn rate matched at 0, 1, 3, 7 and 20 misses; 11 live mistakes each added a step; flat at 0% health",
    "script_errors": 0,
    "failed_checks": 0,
    "not_tested": [
      "a real hand on a real mouse",
      "other screen sizes",
      "a built game"
    ]
  },
  "verification_exit_code": 0
}
```

## Updated scripts

### Scripts/UI/SurgeryMonitors.cs

```csharp
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>
    /// A heart monitor line. A new sample is taken every 1/60 s of song time, so it stays in
    /// step with the music whatever the frame rate is. With no mistakes the peaks land on the
    /// beat; each mistake makes it faster, taller and shakier.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class EcgTrace : MaskableGraphic
    {
        public const int SampleHz = 60;
        private const int Length = SampleHz * 3;
        private const float Thickness = 3f;
        private const float SpikeSeconds = 0.35f;

        // What one mistake adds, and where it stops so the line stays readable.
        public const float BpmPerMiss = 14f;
        public const float AmpPerMiss = 1.12f;
        public const float JitterPerMiss = 1.8f;
        public const float MaxBpm = 220f;
        public const float MaxAmp = 2f;
        public const float MaxJitter = 12f;

        /// <summary>The pain spike as (time from 0 to 1, height). A normal R peak is 1.</summary>
        private static readonly Vector2[] Jag =
        {
            new Vector2(0f, 0f), new Vector2(0.1f, 1.6f), new Vector2(0.22f, -1.1f), new Vector2(0.36f, 1.4f),
            new Vector2(0.5f, -0.9f), new Vector2(0.66f, 0.9f), new Vector2(0.82f, -0.4f), new Vector2(1f, 0f)
        };

        private readonly float[] samples = new float[Length];
        private readonly float[] shake = new float[Length]; // baseline jitter of each sample, in pixels
        private int head; // the oldest sample, and the next one to be written
        private long last;
        private bool started, flat;
        private double beatSeconds, firstBeat, spikeAt = double.NegativeInfinity;
        private double beats; // beats of the heart so far, 0 on the song's first beat

        public long SamplesWritten { get; private set; }
        public int Misses { get; set; }
        public float Bpm => beatSeconds <= 0 ? 0f
            : Mathf.Min(Mathf.Max(MaxBpm, (float)(60.0 / beatSeconds)), (float)(60.0 / beatSeconds) + BpmPerMiss * Misses);
        public float Amplitude => Mathf.Min(MaxAmp, Mathf.Pow(AmpPerMiss, Misses));
        public float Jitter => Mathf.Min(MaxJitter, JitterPerMiss * Misses);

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
                Array.Clear(shake, 0, shake.Length);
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
            Misses = 0;
            Array.Clear(samples, 0, samples.Length);
            Array.Clear(shake, 0, shake.Length);
            SetVerticesDirty();
        }

        public void Advance(double songTime)
        {
            var target = (long)Math.Floor(songTime * SampleHz);
            if (!started || target < last)
            {
                started = true;
                last = target - 1;
                beats = beatSeconds > 0 ? (last / (double)SampleHz - firstBeat) / beatSeconds : 0.0;
            }
            if (target == last) return;
            if (target - last > Length)
            {
                beats += (target - Length - last) / (double)SampleHz * Bpm / 60.0;
                last = target - Length;
            }

            for (var k = last + 1; k <= target; k++)
            {
                // The heart is counted on from where it is, so a faster rate never jumps.
                beats += Bpm / 60.0 / SampleHz;
                samples[head] = Sample(k / (double)SampleHz);
                shake[head] = flat ? 0f : (Mathf.PerlinNoise(k * 0.73f, 0.5f) - 0.5f) * 2f * Jitter;
                head = (head + 1) % Length;
                SamplesWritten++;
            }
            last = target;
            SetVerticesDirty();
        }

        public void Spike(double songTime) => spikeAt = songTime;

        /// <summary>
        /// The heart's P, QRS and T shape at a count of beats. The R peak is on each whole beat;
        /// <paramref name="amplitude"/> makes only the QRS spike taller.
        /// </summary>
        public static float Wave(double beats, double beatSeconds, float amplitude)
        {
            if (beatSeconds <= 0 || beats < -0.5) return 0f;

            var phase = beats - Math.Floor(beats + 0.5); // -0.5 to 0.5, 0 on the beat
            var seconds = phase * beatSeconds;
            // The sample nearest to the beat always gets the full peak.
            if (Math.Abs(seconds) <= 0.5 / SampleHz) return amplitude;
            if (seconds < 0 && seconds > -0.04) return -0.18f * amplitude;
            if (seconds > 0 && seconds < 0.045) return -0.35f * amplitude;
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
            if (u < 0f || u >= 1f) return Wave(beats, Bpm > 0f ? 60.0 / Bpm : 0.0, Amplitude);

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
            var unit = area.height * 0.26f;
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
                var at = (head + i) % Length;
                var y = zero + samples[at] * unit + shake[at];
                return new Vector2(area.xMin + i * step, Mathf.Clamp(y, area.yMin + half, area.yMax - half));
            }
        }
    }

    /// <summary>
    /// The patient pop-up in the top-left corner and the heart monitor in the top-right. The
    /// monitor is only its line: how near death the patient is shows in its colour and shape.
    /// </summary>
    public sealed class SurgeryHud : MonoBehaviour
    {
        private const float Margin = 24f;
        private const float PainSeconds = 0.6f;
        public const float FlashSeconds = 0.15f;
        /// <summary>Above the blood on the camera lens, so it never hides the patient's face.</summary>
        private const int SortingOrder = 60;
        private static readonly Vector2 CardSize = new Vector2(240, 110);
        private static readonly Vector2 MonitorSize = new Vector2(440, 200);
        private static readonly Color32 Screen = new Color32(14, 40, 46, 255);
        public static readonly Color32 FlashColor = new Color32(0xFF, 0x00, 0x00, 255);
        public static readonly Color32 DeadColor = new Color32(0xFF, 0x1E, 0x1E, 255);
        // The line's colour at each share of health left, from most to least.
        private static readonly float[] RampHealth = { 100f, 60f, 35f, 15f };
        private static readonly Color32[] RampColor =
        {
            new Color32(0x00, 0xFF, 0x66, 255), new Color32(0xFF, 0xE6, 0x00, 255),
            new Color32(0xFF, 0x6B, 0x00, 255), new Color32(0xFF, 0x1E, 0x1E, 255)
        };

        private RectTransform popup;
        private Image portrait, frame;
        private Sprite calm, pain;
        private EcgTrace trace;
        private double painUntil, flashUntil;

        public bool ShowingPain { get; private set; }
        public Vector2 PopupSize => popup.sizeDelta;
        public EcgTrace Trace => trace;
        public bool Flashing { get; private set; }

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

        /// <summary>
        /// Call every frame with the song position, the health left from 0 to 100 and the number
        /// of missed and wrong-tool circles so far.
        /// </summary>
        public void Tick(double songTime, float healthPercent, int misses)
        {
            if (misses > trace.Misses) flashUntil = songTime + FlashSeconds;
            trace.Misses = misses;
            if (healthPercent <= 0f) trace.Flat = true;
            trace.Advance(songTime);

            Flashing = songTime < flashUntil;
            trace.color = Flashing ? (Color)FlashColor : trace.Flat ? (Color)DeadColor : Ramp(healthPercent);
            frame.color = Flashing ? (Color)FlashColor : (Color)UiKit.Outline;
            if (ShowingPain && songTime >= painUntil) ShowPortrait(false);
        }

        /// <summary>Green with full health, through yellow and orange, to red.</summary>
        public static Color Ramp(float healthPercent)
        {
            for (var i = 1; i < RampHealth.Length; i++)
                if (healthPercent >= RampHealth[i])
                    return Color.Lerp(RampColor[i], RampColor[i - 1],
                        Mathf.InverseLerp(RampHealth[i], RampHealth[i - 1], healthPercent));
            return RampColor[RampColor.Length - 1];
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
            trace.color = DeadColor;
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

            frame = edge.GetComponent<Image>();

            var window = UiKit.Node(fill.transform, new Vector2(0, 0), new Vector2(412, 172), "EcgWindow");
            window.gameObject.AddComponent<RectMask2D>();
            var line = UiKit.Fill(window, "Ecg");
            trace = line.gameObject.AddComponent<EcgTrace>();
            trace.color = RampColor[0];
            trace.raycastTarget = false;
            trace.Setup(bpm > 0 ? 60.0 / bpm : 0.0, firstBeat);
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
        /// <summary>How far the patient's details were moved up, towards the photo.</summary>
        public const float ProfileLift = 48f;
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

            // Written straight on the folder: no card and no frame.
            var details = UiKit.Node(folder, new Vector2(-355, -86 + ProfileLift), new Vector2(330, 196),
                "PatientProfile");
            Fit(details, file.patientName, 34, 34, 38, Line);
            Rule(details, 8);
            Fit(details, $"Age  {file.age}", 24, -16, 30, Line);
            Rule(details, -40);
            Fit(details, file.procedure, 27, -66, 36, Line);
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

## Play Mode checklist

1. Open a patient file: name, age and operation sit just under the photo with no box round them, and the photo is as before.
2. Move the mouse over **Back** and **Prepare Tools**: each note rises a little. Move over the folder and click: the words and notes tilt and shake with it. Click both notes.
3. Start a surgery: the monitor shows only a green line, with no bar and no numbers.
4. Let circles pass: at each miss the line flashes red, then gets faster, taller, shakier and nearer to red. Try one wrong tool too.
5. Keep missing until the patient is lost: the line goes flat and red.

`verification_exit_code`: **0** (my automatic test: 0 errors, 0 failed checks. Please also try it with your own mouse.)
