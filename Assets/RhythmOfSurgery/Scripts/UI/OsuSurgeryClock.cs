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
