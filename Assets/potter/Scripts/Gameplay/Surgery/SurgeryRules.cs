using System;

namespace Potter
{
    public enum HitGrade { Perfect, Good, Miss }

    public enum EmergencyReason { None, MissStreak, BloodLoss, OrganFailure }

    /// <summary>Tuning numbers for surgery. Times are in seconds.</summary>
    public static class SurgeryRules
    {
        public const double PerfectWindow = 0.045;
        public const double GoodWindow = 0.100;
        /// <summary>A press this close before a note spends that note as a miss.</summary>
        public const double EarlyReach = 0.250;

        public const int DefaultBpm = 110;
        public const int CountInBeats = 4;
        public const int SongBeats = 64;
        public const int TailBeats = 2;

        public const int MissStreakLimit = 3;
        public const float BloodCriticalPercent = 35f;
        public const float BloodLostPerMiss = 9f;
        public const float BloodGainedPerPerfect = 1f;
        public const float BloodAfterRescue = 60f;

        public const double OrganTimeLimit = 10.0;
        public const int OrganHitsNeeded = 5;

        public static HitGrade Judge(double errorSeconds)
        {
            // The small tolerance keeps exactly 45 ms and 100 ms inside their windows.
            var distance = Math.Abs(errorSeconds) - 1e-9;
            if (distance <= PerfectWindow) return HitGrade.Perfect;
            return distance <= GoodWindow ? HitGrade.Good : HitGrade.Miss;
        }
    }
}
