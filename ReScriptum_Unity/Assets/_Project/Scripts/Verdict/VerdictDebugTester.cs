using UnityEngine;

namespace ReScriptum.Verdict
{
    /// <summary>Тимчасовий скрипт для перевірки. Видалити після тестування.</summary>
    public class VerdictDebugTester : MonoBehaviour
    {
        [SerializeField] private VerdictData testVerdict;
        [SerializeField] private int optionIndex;
        [SerializeField] private string missionId = "mission_02";
        [SerializeField] private string saveSlot = "test";

        [ContextMenu("Start Verdict")]
        private void StartTest()
        {
            Debug.Log("[Verdict] Started: " + VerdictManager.Instance.StartVerdict(testVerdict));
        }

        [ContextMenu("Resolve Selected Option")]
        private void ResolveTest()
        {
            VerdictManager.Instance.Resolve(testVerdict.options[optionIndex]);
        }

        [ContextMenu("Log State")]
        private void LogState()
        {
            var m = VerdictManager.Instance;
            string id = testVerdict.targetId;
            Debug.Log($"[Verdict] Execute: {m.ExecutionCount}, Judge: {m.JudgmentCount}, Spare: {m.SpareCount}");
            Debug.Log($"[Verdict] Dead: {m.IsTargetDead(id)}, appears in '{missionId}': {m.ShouldAppearInMission(id, missionId)}");
            Debug.Log($"[Verdict] Resolved: {m.HasResolved(testVerdict.verdictId)}, auto flag: {m.HasFlag(testVerdict.verdictId + ":" + testVerdict.options[optionIndex].type)}");
        }

        [ContextMenu("Save To Disk")]
        private void SaveTest()
        {
            bool ok = VerdictManager.Instance.SaveToDisk(saveSlot);
            Debug.Log($"[Verdict] Saved: {ok}, file: {VerdictSaveStorage.GetPath(saveSlot)}");
        }

        [ContextMenu("Load From Disk")]
        private void LoadTest()
        {
            Debug.Log("[Verdict] Loaded: " + VerdictManager.Instance.LoadFromDisk(saveSlot));
        }

        [ContextMenu("Reset Data (memory only)")]
        private void ResetTest()
        {
            VerdictManager.Instance.ResetData();
        }

        [ContextMenu("Delete Save File")]
        private void DeleteTest()
        {
            VerdictSaveStorage.Delete(saveSlot);
        }
    }
}
