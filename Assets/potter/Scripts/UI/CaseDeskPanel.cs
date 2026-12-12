using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>Case list shown at the desk. Choosing a case loads surgery immediately.</summary>
    public sealed class CaseDeskPanel : MonoBehaviour
    {
        [SerializeField] private CaseCatalogSO catalog;
        [SerializeField] private HubPlayerController player;
        [SerializeField] private GameObject window;
        [SerializeField] private RectTransform list;
        [SerializeField] private Button buttonTemplate;
        [SerializeField] private string surgerySceneName = "SurgeryScene";

        private bool built;

        public bool IsOpen => window.activeSelf;

        private void Awake()
        {
            window.SetActive(false);
            buttonTemplate.gameObject.SetActive(false);
        }

        public void Open()
        {
            Build();
            window.SetActive(true);
            player.CanMove = false;
        }

        public void Close()
        {
            window.SetActive(false);
            player.CanMove = true;
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (UnifiedInputAdapter.CancelPressed)
            {
                Close();
                return;
            }

            var number = UnifiedInputAdapter.NumberPressed;
            if (number >= 1 && number <= catalog.Cases.Count) Select(catalog.Cases[number - 1]);
        }

        public void Select(CaseFileSO caseFile)
        {
            if (caseFile == null) return;

            RecordAttempt(caseFile.caseId);
            CaseSession.SelectedCase = caseFile;
            SceneManager.LoadScene(surgerySceneName);
        }

        private void Build()
        {
            if (built) return;
            built = true;

            var saved = new CaseSaveService().Load();
            for (var i = 0; i < catalog.Cases.Count; i++)
            {
                var caseFile = catalog.Cases[i];
                var record = saved.records.Find(r => r.caseId == caseFile.caseId);
                var button = Instantiate(buttonTemplate, list);
                button.GetComponentInChildren<Text>().text =
                    $"{i + 1}.  {caseFile.patientName} - {caseFile.condition}\n" +
                    $"Difficulty {caseFile.difficulty}   {caseFile.bpm} BPM   Attempts {record?.attempts ?? 0}";
                button.onClick.AddListener(() => Select(caseFile));
                button.gameObject.SetActive(true);
            }
        }

        /// <summary>A failed save is logged and does not stop the player from starting surgery.</summary>
        private static void RecordAttempt(string caseId)
        {
            try
            {
                var service = new CaseSaveService();
                var data = service.Load();
                var record = data.GetOrCreate(caseId);
                record.status = CaseStatus.InProgress;
                record.attempts++;
                service.Save(data);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Potter] Could not save case progress: {e.Message}");
            }
        }
    }
}
