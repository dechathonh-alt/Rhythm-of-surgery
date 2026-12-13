using System;

namespace Potter
{
    /// <summary>
    /// The patient's four vital signs. Blood and anesthesia are kept in SurgeryRun so they
    /// the rest of the progress; heart and breath rate follow from them.
    /// </summary>
    public sealed class PatientVitalsEngine
    {
        public const double HeartMinBpm = 60.0;
        public const double HeartMaxBpm = 180.0;
        public const double BreathMinHz = 0.2;
        public const double BreathMaxHz = 0.5;
        public const double FullBloodMl = 5000.0;
        /// <summary>At this volume the patient is lost. It equals 0 percent blood.</summary>
        public const double FailBloodMl = 2500.0;
        /// <summary>Song seconds for anesthesia to run from 100 to 0 percent.</summary>
        public const double AnesthesiaSeconds = 90.0;
        public const float AnesthesiaLostPerMiss = 4f;

        private readonly SurgeryRun run;

        public PatientVitalsEngine(SurgeryRun run) => this.run = run;

        public double HeartRateBpm => Clamp(
            72.0 + run.missStreak * 15.0 + (100.0 - run.blood) * 0.6 + (100.0 - run.anesthesia) * 0.3,
            HeartMinBpm, HeartMaxBpm);

        public double BreathCycleHz =>
            BreathMinHz + (BreathMaxHz - BreathMinHz) * (HeartRateBpm - HeartMinBpm) / (HeartMaxBpm - HeartMinBpm);

        public double BloodVolumeMl => FailBloodMl + (FullBloodMl - FailBloodMl) * Clamp(run.blood, 0.0, 100.0) / 100.0;

        public float AnesthesiaPct => run.anesthesia;

        public bool IsFailState => run.blood <= 0f;

        public void Drain(double songSeconds)
        {
            if (songSeconds > 0) Lose((float)(songSeconds * 100.0 / AnesthesiaSeconds));
        }

        public void OnMiss() => Lose(AnesthesiaLostPerMiss);

        private void Lose(float percent) => run.anesthesia = Math.Max(0f, run.anesthesia - percent);

        private static double Clamp(double value, double min, double max) => Math.Max(min, Math.Min(max, value));
    }
}
