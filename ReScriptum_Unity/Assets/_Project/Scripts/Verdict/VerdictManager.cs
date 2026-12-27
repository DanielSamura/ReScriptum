using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReScriptum.Verdict
{
    /// <summary>
    /// Уся логіка Вироку: лічильники, прапорці, долі цілей. Нічого не знає про бій і UI,
    /// лише повідомляє про події. Об'єкт має бути кореневим у сцені (DontDestroyOnLoad).
    /// </summary>
    public class VerdictManager : MonoBehaviour
    {
        public static VerdictManager Instance { get; private set; }

        public event Action<VerdictData> VerdictStarted;
        public event Action<VerdictData, VerdictOption> VerdictResolved;

        private VerdictSaveData data = new VerdictSaveData();
        private VerdictData current;

        public int ExecutionCount => data.executionCount;
        public int JudgmentCount => data.judgmentCount;
        public int SpareCount => data.spareCount;
        public bool IsVerdictActive => current != null;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        // Статичні дані переживають Play-сесії, якщо в редакторі вимкнено domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Instance = null;
        }

        // ---------- Вироки ----------

        public bool HasResolved(string verdictId)
        {
            return data.records.Exists(r => r.verdictId == verdictId);
        }

        public bool StartVerdict(VerdictData verdict)
        {
            if (verdict == null || string.IsNullOrEmpty(verdict.verdictId))
            {
                Debug.LogError("[Verdict] Вирок порожній або без verdictId.");
                return false;
            }
            if (IsVerdictActive || HasResolved(verdict.verdictId)) return false;

            current = verdict;
            VerdictStarted?.Invoke(verdict);
            return true;
        }

        public void Resolve(VerdictOption option)
        {
            if (current == null || option == null || !current.options.Contains(option))
            {
                Debug.LogWarning("[Verdict] Немає активного вироку або опція не належить йому.");
                return;
            }

            VerdictData resolved = current;

            data.records.Add(new VerdictRecord { verdictId = resolved.verdictId, type = option.type });

            switch (option.type)
            {
                case VerdictType.Execute: data.executionCount++; break;
                case VerdictType.Judge: data.judgmentCount++; break;
                case VerdictType.Spare: data.spareCount++; break;
                // Interrogate не змінює лічильники
            }

            // Автоматичний прапорець: "verdictId:Тип"
            SetFlag(resolved.verdictId + ":" + option.type);

            // Власні прапорці опції
            if (option.setFlags != null)
            {
                foreach (string flag in option.setFlags) SetFlag(flag);
            }

            // Доля цілі (нове рішення перезаписує попередню)
            if (!string.IsNullOrEmpty(resolved.targetId))
            {
                TargetState state = FindTarget(resolved.targetId);
                if (state == null)
                {
                    state = new TargetState { targetId = resolved.targetId };
                    data.targets.Add(state);
                }
                state.fate = option.fate;
                state.returnMissionId = option.fate == TargetFate.Returns ? option.returnMissionId : null;
            }

            current = null;
            VerdictResolved?.Invoke(resolved, option);
        }

        // ---------- Прапорці ----------

        public void SetFlag(string flag)
        {
            if (string.IsNullOrEmpty(flag) || data.flags.Contains(flag)) return;
            data.flags.Add(flag);
        }

        public bool HasFlag(string flag)
        {
            return data.flags.Contains(flag);
        }

        // ---------- Долі цілей ----------

        private TargetState FindTarget(string targetId)
        {
            return data.targets.Find(t => t.targetId == targetId);
        }

        public bool TryGetTarget(string targetId, out TargetState state)
        {
            state = FindTarget(targetId);
            return state != null;
        }

        public bool IsTargetDead(string targetId)
        {
            return TryGetTarget(targetId, out TargetState s) && s.fate == TargetFate.Dead;
        }

        // Чи має ця ціль з'явитися в цій місії (для повторних зустрічей)
        public bool ShouldAppearInMission(string targetId, string missionId)
        {
            if (!TryGetTarget(targetId, out TargetState s) || s.fate != TargetFate.Returns) return false;
            return string.IsNullOrEmpty(s.returnMissionId) || s.returnMissionId == missionId;
        }

        // ---------- Збереження ----------

        public VerdictSaveData GetSaveData() => data;

        public void LoadSaveData(VerdictSaveData loaded)
        {
            data = loaded ?? new VerdictSaveData();

            // Захист від порожніх списків у старих або пошкоджених файлах
            if (data.records == null) data.records = new List<VerdictRecord>();
            if (data.flags == null) data.flags = new List<string>();
            if (data.targets == null) data.targets = new List<TargetState>();

            current = null;
        }

        public void ResetData()
        {
            LoadSaveData(null);
        }

        public bool SaveToDisk(string slot)
        {
            return VerdictSaveStorage.Save(data, slot);
        }

        public bool LoadFromDisk(string slot)
        {
            VerdictSaveData loaded = VerdictSaveStorage.Load(slot);
            if (loaded == null) return false;

            LoadSaveData(loaded);
            return true;
        }
    }
}
