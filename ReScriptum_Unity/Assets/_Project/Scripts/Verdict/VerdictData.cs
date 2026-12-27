using System.Collections.Generic;
using UnityEngine;

namespace ReScriptum.Verdict
{
    [CreateAssetMenu(fileName = "Verdict_", menuName = "ReScriptum/Verdict Data")]
    public class VerdictData : ScriptableObject
    {
        [Tooltip("Унікальний id цього вироку, наприклад heaven_deserter_01. Для повторної зустрічі з тим самим ворогом потрібен інший verdictId.")]
        public string verdictId;

        [Tooltip("Постійний id ворога, однаковий у всіх його зустрічах, наприклад deserter_marek")]
        public string targetId;

        public string targetName;
        [TextArea] public string situationText;
        public List<VerdictOption> options = new List<VerdictOption>();
    }
}
