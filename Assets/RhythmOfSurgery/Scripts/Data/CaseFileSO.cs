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
        public int age = 30;
        [Tooltip("The operation, shown on the patient profile.")]
        public string procedure;
        [Tooltip("1 Easy, 2 Medium, 3 Hard. It picks the song and the hit window.")]
        [Range(1, 4)] public int difficulty = 1;

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(caseId)) caseId = name;
        }
    }
}
