namespace Potter
{
    public enum ActionOutcome { None, Won, Lost }

    /// <summary>Progress of the current surgery. It survives the trip to the action scene.</summary>
    public sealed class SurgeryRun
    {
        public int nextNote;
        public double songTime;
        public float blood = 100f;
        public int missStreak;
        public int perfects;
        public int goods;
        public int misses;

        public bool organActive;
        public bool organDone;
        public double organDeadline;
        public int organHits;

        public EmergencyReason emergency;
        public ActionOutcome actionOutcome;

        /// <summary>0-100: a Perfect counts fully and a Good counts 60 percent.</summary>
        public int Score(int noteCount) =>
            noteCount <= 0 ? 0 : (perfects * 100 + goods * 60) / noteCount;

        public float HeartRate => 72f + missStreak * 15f + (100f - blood) * 0.6f;

        /// <summary>Applies a won action fight so the same emergency does not fire again at once.</summary>
        public void ResumeAfterRescue()
        {
            missStreak = 0;
            if (blood < SurgeryRules.BloodAfterRescue) blood = SurgeryRules.BloodAfterRescue;
            if (organActive) organDone = true;
            organActive = false;
            emergency = EmergencyReason.None;
            actionOutcome = ActionOutcome.None;
        }
    }
}
