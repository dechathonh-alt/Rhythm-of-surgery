using System;

namespace Potter
{
    /// <summary>WrongTool is a hit with another tool in the hand than the circle asks for.</summary>
    public enum HitGrade { Perfect, Good, Ok, WrongTool, Miss }

    /// <summary>Tuning numbers for surgery. Times are in seconds.</summary>
    public static class SurgeryRules
    {
        // How far from the beat a hit may be, early or late. The same on every difficulty.
        public const double PerfectWindow = 0.110;
        public const double GoodWindow = 0.185;
        public const double OkWindow = 0.250;
        public const int PerfectScore = 300, GoodScore = 200, OkScore = 100;
        /// <summary>A click on a circle this early spends it as a miss. Earlier clicks are ignored.</summary>
        public const double EarlyReach = 0.400;
        /// <summary>A slider or hold counts once this share of it has been held.</summary>
        public const double HoldToComplete = 0.6;

        public const float BloodLostPerMiss = 9f;
        /// <summary>The wrong tool costs less than missing, unless a tool makes a miss cheaper still.</summary>
        public const float BloodLostPerWrongTool = 6f;
        public const float BloodGainedPerPerfect = 1f;
        public const double OrganTimeLimit = 10.0;
        public const int OrganHitsNeeded = 5;
        /// <summary>Blood lost when the organ timer runs out.</summary>
        public const float OrganFailBloodLost = 15f;

        public static HitGrade Judge(double errorSeconds)
        {
            // The small tolerance keeps an error of exactly one window's length inside it.
            var distance = Math.Abs(errorSeconds) - 1e-9;
            if (distance <= PerfectWindow) return HitGrade.Perfect;
            if (distance <= GoodWindow) return HitGrade.Good;
            return distance <= OkWindow ? HitGrade.Ok : HitGrade.Miss;
        }
    }

    /// <summary>The four levels: names, pay and how their charts are built.</summary>
    public static class DifficultyRules
    {
        private static readonly string[] Names = { "Easy", "Medium", "Hard", "Very Hard" };

        /// <summary>0, 1 or 2 for a case difficulty of 1, 2 or 3.</summary>
        public static int Index(int difficulty) => Math.Max(1, Math.Min(4, difficulty)) - 1;
        public static string Name(int difficulty) => Names[Index(difficulty)];

        /// <summary>Coins for a finished surgery. accuracy is 0 to 100.</summary>
        // Levels 1 to 4. Notes per second of play, seconds a circle is on screen before its beat,
        // pixels from one circle to the next, and the chance the next circle asks for another tool.
        private static readonly double[] Nps = { 1.4, 2.1, 2.8, 3.6 };
        private static readonly double[] Approach = { 1.15, 0.95, 0.80, 0.65 };
        private static readonly float[] Jump = { 180f, 250f, 320f, 390f };
        private static readonly double[] Switch = { 0.20, 0.35, 0.50, 0.65 };

        public static double NotesPerSecond(int difficulty) => Nps[Index(difficulty)];
        public static double ApproachSeconds(int difficulty) => Approach[Index(difficulty)];
        public static float JumpPixels(int difficulty) => Jump[Index(difficulty)];
        public static double SwitchChance(int difficulty) => Switch[Index(difficulty)];

        public static int Coins(int difficulty, int accuracy) => accuracy * (Index(difficulty) + 2);
    }
}
