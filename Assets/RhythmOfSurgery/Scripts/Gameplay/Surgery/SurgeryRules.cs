using System;

namespace Potter
{
    public enum HitGrade { Perfect, Good, Miss }

    /// <summary>Tuning numbers for surgery. Times are in seconds.</summary>
    public static class SurgeryRules
    {
        /// <summary>A hit this close to the beat, as a share of the window, is Perfect.</summary>
        public const double PerfectShare = 0.5;
        /// <summary>A click on a circle this early spends it as a miss. Earlier clicks are ignored.</summary>
        public const double EarlyReach = 0.400;
        /// <summary>A slider or hold counts once this share of it has been held.</summary>
        public const double HoldToComplete = 0.6;

        public const float BloodLostPerMiss = 9f;
        public const float BloodGainedPerPerfect = 1f;
        public const double OrganTimeLimit = 10.0;
        public const int OrganHitsNeeded = 5;
        /// <summary>Blood lost when the organ timer runs out.</summary>
        public const float OrganFailBloodLost = 15f;

        public static HitGrade Judge(double errorSeconds, double window)
        {
            // The small tolerance keeps an error of exactly one window's length inside it.
            var distance = Math.Abs(errorSeconds) - 1e-9;
            if (distance <= window * PerfectShare) return HitGrade.Perfect;
            return distance <= window ? HitGrade.Good : HitGrade.Miss;
        }
    }

    /// <summary>The three difficulties: hit windows and pay.</summary>
    public static class DifficultyRules
    {
        private static readonly string[] Names = { "Easy", "Medium", "Hard" };
        /// <summary>A hit within this many seconds of the beat counts.</summary>
        private static readonly double[] Windows = { 0.140, 0.100, 0.070 };

        /// <summary>0, 1 or 2 for a case difficulty of 1, 2 or 3.</summary>
        public static int Index(int difficulty) => Math.Max(1, Math.Min(3, difficulty)) - 1;
        public static string Name(int difficulty) => Names[Index(difficulty)];
        public static double Window(int difficulty) => Windows[Index(difficulty)];

        /// <summary>Coins for a finished surgery. accuracy is 0 to 100.</summary>
        public static int Coins(int difficulty, int accuracy) => accuracy * (Index(difficulty) + 2);
    }
}
