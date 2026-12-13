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
