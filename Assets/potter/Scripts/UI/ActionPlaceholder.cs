using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>Stand-in for the 2.5D action fight until Phase 4: the player picks the result.</summary>
    public sealed class ActionPlaceholder : MonoBehaviour
    {
        [SerializeField] private Text label;
        [SerializeField] private string surgerySceneName = "SurgeryScene";

        private void Start()
        {
            label.text = "ACTION ROOM\n\nThe 2.5D fight arrives in Phase 4\n\n" +
                         "Enter: win and go back to surgery\nBackspace: lose the patient";
        }

        private void Update()
        {
            if (UnifiedInputAdapter.ConfirmPressed) Finish(ActionOutcome.Won);
            else if (UnifiedInputAdapter.BackspacePressed) Finish(ActionOutcome.Lost);
        }

        public void Finish(ActionOutcome outcome)
        {
            if (CaseSession.Run != null) CaseSession.Run.actionOutcome = outcome;
            SceneManager.LoadScene(surgerySceneName);
        }
    }
}
