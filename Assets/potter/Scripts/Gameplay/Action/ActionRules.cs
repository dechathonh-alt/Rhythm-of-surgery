using System;

namespace Potter
{
    /// <summary>Tuning numbers for the action fight that are not tied to one character.</summary>
    public static class ActionRules
    {
        public const float OrganRepairHoldSeconds = 2.5f;
        /// <summary>Patient blood percent lost per second for each open bleed.</summary>
        public const float BloodDrainPerBleed = 0.35f;
        public const float BloodPerStabilize = 10f;
        /// <summary>A fight never starts with less than this much patient blood.</summary>
        public const float MinStartBlood = 30f;

        public static int OrganCount(int difficulty) => difficulty >= 3 ? 3 : 2;
        public static int BleedCount(int difficulty) => Math.Max(1, difficulty) + 1;
        public static int MeleeCount(int difficulty) => Math.Max(1, difficulty) + 1;
        public static int RangedCount(int difficulty) => Math.Max(1, difficulty);

        /// <summary>Losing is checked first: a dead patient cannot be rescued by the last repair.</summary>
        public static ActionOutcome Evaluate(float playerHealth, float patientBlood, int organsLeft)
        {
            if (playerHealth <= 0f || patientBlood <= 0f) return ActionOutcome.Lost;
            return organsLeft <= 0 ? ActionOutcome.Won : ActionOutcome.None;
        }
    }

    public struct Cooldown
    {
        private float readyAt;

        public float Remaining(float now) => Math.Max(0f, readyAt - now);

        public bool TryUse(float now, float duration)
        {
            if (now < readyAt) return false;
            readyAt = now + duration;
            return true;
        }
    }

    /// <summary>Hold-to-repair. Letting go starts over.</summary>
    public struct RepairProgress
    {
        private float held;

        public bool Done { get; private set; }
        public float Fraction => Done ? 1f : held / ActionRules.OrganRepairHoldSeconds;

        /// <returns>True only on the call that finishes the repair.</returns>
        public bool Tick(bool holding, float deltaTime)
        {
            if (Done) return false;
            held = holding ? held + deltaTime : 0f;
            if (held < ActionRules.OrganRepairHoldSeconds) return false;
            Done = true;
            return true;
        }
    }
}
