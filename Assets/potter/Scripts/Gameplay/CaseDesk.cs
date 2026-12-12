using UnityEngine;

namespace Potter
{
    /// <summary>Opens the case list when the player presses E near the desk.</summary>
    public sealed class CaseDesk : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float interactRange = 2.2f;
        [SerializeField] private HubPlayerController player;
        [SerializeField] private CaseDeskPanel panel;
        [SerializeField] private GameObject prompt;

        public bool PlayerInRange
        {
            get
            {
                if (player == null) return false;
                var offset = player.transform.position - transform.position;
                offset.y = 0f;
                return offset.sqrMagnitude <= interactRange * interactRange;
            }
        }

        private void Update()
        {
            var canOpen = !panel.IsOpen && PlayerInRange;
            prompt.SetActive(canOpen);
            if (canOpen && UnifiedInputAdapter.InteractPressed) panel.Open();
        }
    }
}
