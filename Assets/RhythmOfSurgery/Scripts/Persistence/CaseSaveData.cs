using System;
using System.Collections.Generic;

namespace Potter
{
    public enum CaseStatus
    {
        NotStarted = 0,
        InProgress = 1,
        Completed = 2,
        PatientLost = 3
    }

    [Serializable]
    public sealed class CaseRecord
    {
        public string caseId;
        public CaseStatus status;
        public int attempts;
        public int bestScore;
    }

    [Serializable]
    public sealed class CaseSaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public List<CaseRecord> records = new List<CaseRecord>();
        public int coins;
        public List<string> ownedTools = new List<string>();
        public List<string> equippedTools = new List<string>();

        public CaseRecord GetOrCreate(string caseId)
        {
            if (string.IsNullOrWhiteSpace(caseId))
                throw new ArgumentException("caseId is empty", nameof(caseId));

            var record = records.Find(r => r.caseId == caseId);
            if (record == null)
            {
                record = new CaseRecord { caseId = caseId };
                records.Add(record);
            }
            return record;
        }
    }
}
