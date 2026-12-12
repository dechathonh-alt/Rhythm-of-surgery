using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>Stand-in for surgery until Phase 3: shows the chosen case and returns to the hub.</summary>
    public sealed class SurgeryPlaceholder : MonoBehaviour
    {
        [SerializeField] private Text label;
        [SerializeField] private string hospitalSceneName = "HospitalScene";

        private void Start()
        {
            var chosen = CaseSession.SelectedCase;
            var details = chosen == null
                ? "No case selected"
                : $"{chosen.patientName}\n{chosen.condition}\nDifficulty {chosen.difficulty}   {chosen.bpm} BPM";
            label.text = $"SURGERY ROOM\n\n{details}\n\nBeat gameplay arrives in Phase 3\nPress Esc to return";
        }

        private void Update()
        {
            if (UnifiedInputAdapter.CancelPressed) SceneManager.LoadScene(hospitalSceneName);
        }
    }
}
