using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Potter
{
    /// <summary>Runs one surgery: plays the beat, reads keys and leaves for the action scene.</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class SurgeryController : MonoBehaviour
    {
        private enum Phase { Playing, Emergency, Ended }

        [SerializeField] private CaseCatalogSO catalog;
        [SerializeField] private SurgeryView view;
        [Tooltip("Positive values help when your hits read as late.")]
        [SerializeField] private float inputOffsetMs;
        [SerializeField] private string hospitalSceneName = "HospitalScene";
        [SerializeField] private string actionSceneName = "ActionScene";

        private const float EmergencyPause = 2f;

        private readonly SongClock clock = new SongClock();
        private AudioSource audioSource;
        private CaseFileSO caseFile;
        private SurgeryChart chart;
        private SurgerySim sim;
        private Phase phase;
        private float emergencyTimer;

        public SurgeryRun Run => sim.Run;

        private void Start()
        {
            // Pressing Play directly in SurgeryScene uses the first case.
            if (CaseSession.SelectedCase == null) CaseSession.SelectedCase = catalog.Cases[0];
            caseFile = CaseSession.SelectedCase;
            var run = CaseSession.Run ?? (CaseSession.Run = new SurgeryRun());

            chart = SurgeryChart.Build(caseFile.caseId, caseFile.bpm, caseFile.difficulty);
            view.Build($"{caseFile.patientName}  -  {caseFile.condition}  -  {caseFile.bpm} BPM", chart);
            sim = new SurgerySim(chart, run);
            sim.Judged += view.ShowHit;

            if (run.actionOutcome == ActionOutcome.Lost)
            {
                view.Refresh(chart, run, run.songTime);
                End(CaseStatus.PatientLost, "PATIENT LOST");
                return;
            }

            var from = 0.0;
            if (run.actionOutcome == ActionOutcome.Won)
            {
                // Back up one bar from the saved time so the player can find the beat again.
                from = Math.Max(0.0, run.songTime - SurgeryRules.CountInBeats * chart.BeatSeconds);
                run.ResumeAfterRescue();
            }

            audioSource = GetComponent<AudioSource>();
            audioSource.clip = caseFile.audioClip;
            if (audioSource.clip == null)
                Debug.LogWarning($"[Potter] {caseFile.name} has no audio. Run Potter > Generate Beat WAVs.");
            clock.Play(audioSource, from);
        }

        private void Update()
        {
            if (UnifiedInputAdapter.CancelPressed || (phase == Phase.Ended && UnifiedInputAdapter.ConfirmPressed))
            {
                CaseSession.Run = null;
                SceneManager.LoadScene(hospitalSceneName);
                return;
            }

            if (phase == Phase.Emergency)
            {
                emergencyTimer -= Time.deltaTime;
                if (emergencyTimer <= 0f) SceneManager.LoadScene(actionSceneName);
                return;
            }

            if (phase != Phase.Playing) return;

            var now = clock.Now;
            var judgeTime = now - inputOffsetMs / 1000.0;

            // Keys are read before late notes expire, so a press on the last frame still counts.
            foreach (SurgeryLane lane in Enum.GetValues(typeof(SurgeryLane)))
                if (UnifiedInputAdapter.LanePressed(lane)) sim.Press(lane, judgeTime);
            sim.Tick(judgeTime);

            view.Refresh(chart, sim.Run, now);

            if (sim.Run.emergency != EmergencyReason.None) BeginEmergency(now);
            else if (sim.Finished) Complete();
        }

        private void BeginEmergency(double songTime)
        {
            phase = Phase.Emergency;
            emergencyTimer = EmergencyPause;
            sim.Run.songTime = songTime;
            audioSource.Stop();

            var reason = sim.Run.emergency == EmergencyReason.MissStreak ? $"{SurgeryRules.MissStreakLimit} misses in a row"
                : sim.Run.emergency == EmergencyReason.BloodLoss ? "Blood loss is critical"
                : "Organ failure";
            view.ShowPanel($"EMERGENCY!\n\n{reason}");
        }

        private void Complete()
        {
            var score = sim.Run.Score(chart.Notes.Count);
            End(CaseStatus.Completed, $"SURGERY COMPLETE\n\nScore {score}");
        }

        private void End(CaseStatus status, string message)
        {
            phase = Phase.Ended;
            SaveResult(status);
            CaseSession.Run = null;
            view.ShowPanel($"{message}\n\nPress Enter to return");
        }

        /// <summary>A failed save is logged and does not stop the result screen.</summary>
        private void SaveResult(CaseStatus status)
        {
            try
            {
                var service = new CaseSaveService();
                var data = service.Load();
                var record = data.GetOrCreate(caseFile.caseId);
                record.status = status;
                if (status == CaseStatus.Completed)
                    record.bestScore = Mathf.Max(record.bestScore, sim.Run.Score(chart.Notes.Count));
                service.Save(data);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Potter] Could not save case result: {e.Message}");
            }
        }
    }
}
