namespace Potter
{
    /// <summary>Progress of the current surgery.</summary>
    public sealed class SurgeryRun
    {
        public int nextNote;
        public float blood = 100f;
        public float anesthesia = 100f;
        public int missStreak;
        public int perfects;
        public int goods;
        public int combo;
        public int maxCombo;
        public int misses;

        public bool organActive;
        public bool organDone;
        public double organDeadline;
        public int organHits;

        /// <summary>0-100 over the given number of notes: a Perfect counts fully, a Good 70 percent.</summary>
        public int Accuracy(int noteCount) =>
            noteCount <= 0 ? 0 : (perfects * 100 + goods * 70) / noteCount;
    }
}
