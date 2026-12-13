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
