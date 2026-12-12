using System;

namespace Potter
{
    public struct HitResult
    {
        public HitGrade grade;
        /// <summary>Negative is early. NaN when no key was pressed or no note was near.</summary>
        public double error;
    }

    /// <summary>Surgery rules with no Unity objects, so they can be tested with made-up times.</summary>
    public sealed class SurgerySim
    {
        private readonly SurgeryChart chart;
        private double lastAutoMissTime = double.NegativeInfinity;

        public SurgeryRun Run { get; }
        public event Action<HitResult> Judged;

        public SurgerySim(SurgeryChart chart, SurgeryRun run)
        {
            this.chart = chart;
            Run = run;
        }

        public bool Finished => Run.nextNote >= chart.Notes.Count;

        public void Press(SurgeryLane lane, double time)
        {
            if (Finished || Run.emergency != EmergencyReason.None) return;

            var note = chart.Notes[Run.nextNote];
            var error = time - note.time;

            // Presses during the count-in are practice taps.
            if (error < -2.0 * chart.BeatSeconds) return;

            if (SurgeryRules.Judge(error) != HitGrade.Miss)
            {
                Run.nextNote++;
                Apply(lane == note.lane ? SurgeryRules.Judge(error) : HitGrade.Miss, error);
            }
            else if (error < 0 && -error <= SurgeryRules.EarlyReach)
            {
                Run.nextNote++;
                Apply(HitGrade.Miss, error);
            }
            else if (time - lastAutoMissTime > SurgeryRules.EarlyReach)
            {
                Apply(HitGrade.Miss, double.NaN);
            }
            // Otherwise the press is late for a note that was already counted as a miss.
        }

        public void Tick(double time)
        {
            while (!Finished && Run.emergency == EmergencyReason.None
                   && time - chart.Notes[Run.nextNote].time > SurgeryRules.GoodWindow + 1e-9)
            {
                lastAutoMissTime = chart.Notes[Run.nextNote].time + SurgeryRules.GoodWindow;
                Run.nextNote++;
                Apply(HitGrade.Miss, double.NaN);
            }

            if (Run.emergency != EmergencyReason.None || Finished) return;

            if (!Run.organDone && !Run.organActive && time >= chart.OrganEventTime)
            {
                Run.organActive = true;
                Run.organHits = 0;
                Run.organDeadline = time + SurgeryRules.OrganTimeLimit;
            }
            else if (Run.organActive && time >= Run.organDeadline)
            {
                Run.emergency = EmergencyReason.OrganFailure;
            }
        }

        private void Apply(HitGrade grade, double error)
        {
            if (grade == HitGrade.Miss)
            {
                Run.misses++;
                Run.missStreak++;
                Run.blood = Math.Max(0f, Run.blood - SurgeryRules.BloodLostPerMiss);
                if (Run.organActive) Run.organHits = 0;
            }
            else
            {
                Run.missStreak = 0;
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

            if (Run.blood < SurgeryRules.BloodCriticalPercent) Run.emergency = EmergencyReason.BloodLoss;
            else if (Run.missStreak >= SurgeryRules.MissStreakLimit) Run.emergency = EmergencyReason.MissStreak;

            Judged?.Invoke(new HitResult { grade = grade, error = error });
        }
    }
}
