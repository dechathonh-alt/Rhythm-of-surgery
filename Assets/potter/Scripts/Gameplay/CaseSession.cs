using UnityEngine;

namespace Potter
{
    /// <summary>Carries the chosen case and its surgery progress between scenes.</summary>
    public static class CaseSession
    {
        private static CaseFileSO selectedCase;

        /// <summary>Choosing a case always starts a fresh surgery.</summary>
        public static CaseFileSO SelectedCase
        {
            get => selectedCase;
            set
            {
                selectedCase = value;
                Run = null;
            }
        }

        /// <summary>Null until surgery starts, and again once it has ended.</summary>
        public static SurgeryRun Run { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() => SelectedCase = null;
    }
}
