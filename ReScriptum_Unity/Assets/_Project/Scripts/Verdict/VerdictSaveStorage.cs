using System;
using System.IO;
using UnityEngine;

namespace ReScriptum.Verdict
{
    /// <summary>
    /// Тимчасове окреме збереження Вироку в JSON. Коли з'явиться загальна система збереження,
    /// VerdictSaveData стане одним полем у ній, а цей клас можна буде прибрати.
    /// </summary>
    public static class VerdictSaveStorage
    {
        public static string GetPath(string slot)
        {
            return Path.Combine(Application.persistentDataPath, "verdict_" + slot + ".json");
        }

        public static bool Exists(string slot)
        {
            return File.Exists(GetPath(slot));
        }

        public static bool Save(VerdictSaveData data, string slot)
        {
            if (data == null || string.IsNullOrEmpty(slot)) return false;

            string path = GetPath(slot);
            string tempPath = path + ".tmp";

            try
            {
                // Спершу тимчасовий файл, щоб збій посеред запису не зіпсував старе збереження
                File.WriteAllText(tempPath, JsonUtility.ToJson(data, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tempPath, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[Verdict] Не вдалося зберегти: " + e.Message);
                return false;
            }
        }

        public static VerdictSaveData Load(string slot)
        {
            string path = GetPath(slot);
            if (!File.Exists(path)) return null;

            try
            {
                return JsonUtility.FromJson<VerdictSaveData>(File.ReadAllText(path));
            }
            catch (Exception e)
            {
                Debug.LogError("[Verdict] Не вдалося прочитати: " + e.Message);
                return null;
            }
        }

        public static void Delete(string slot)
        {
            string path = GetPath(slot);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
