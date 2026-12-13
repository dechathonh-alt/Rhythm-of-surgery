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
