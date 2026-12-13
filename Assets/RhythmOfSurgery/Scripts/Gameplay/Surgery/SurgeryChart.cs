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
