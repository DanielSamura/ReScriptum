using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReScriptum.Verdict
{
    [Serializable]
    public class VerdictOption
    {
        public VerdictType type;
        public string label;
        [TextArea] public string description;

        [Header("Наслідки")]
        [Tooltip("Що буде з ціллю після цього рішення")]
        public TargetFate fate = TargetFate.Dead;

        [Tooltip("Для Returns: місія повернення. Порожньо = будь-яка")]
        public string returnMissionId;

        [Tooltip("Додаткові сюжетні прапорці")]
        public List<string> setFlags = new List<string>();
    }
}
