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
