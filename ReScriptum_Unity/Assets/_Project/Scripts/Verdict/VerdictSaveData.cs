using System;
using System.Collections.Generic;

namespace ReScriptum.Verdict
{
    [Serializable]
    public class VerdictRecord
    {
        public string verdictId;
        public VerdictType type;
    }

    [Serializable]
    public class TargetState
    {
        public string targetId;
        public TargetFate fate;
        public string returnMissionId;
    }

    [Serializable]
    public class VerdictSaveData
    {
        public int saveVersion = 1; // для міграцій, якщо структура змінюватиметься
        public int executionCount;
        public int judgmentCount;
        public int spareCount;
        public List<VerdictRecord> records = new List<VerdictRecord>();
        public List<string> flags = new List<string>();
        public List<TargetState> targets = new List<TargetState>();
    }
}
