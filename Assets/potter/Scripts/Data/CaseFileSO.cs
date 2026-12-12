using UnityEngine;

namespace Potter
{
    /// <summary>Authoring data for one surgery case. Runtime progress lives in CaseSaveData, not here.</summary>
    [CreateAssetMenu(fileName = "Case_", menuName = "Potter/Case File")]
    public sealed class CaseFileSO : ScriptableObject
    {
        [Tooltip("Stable save key. Do not change after players have saves.")]
        public string caseId;
        public string patientName;
        [TextArea] public string condition;
        [Range(1, 5)] public int difficulty = 1;
        [Min(1)] public int bpm = 110;
        public AudioClip audioClip;

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(caseId)) caseId = name;
        }
    }
}
