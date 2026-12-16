using UnityEngine;
using ReScriptum.Combat;

namespace ReScriptum.Levels
{
    /// <summary>
    /// A pit. Anything with a Health component that falls into it dies at once, even if it is invulnerable
    /// (for example in the middle of a dodge). Eleanor then comes back at her respawn point.
    /// Put it on an object with a Collider 2D that has Is Trigger switched on, below the level.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class KillZone : MonoBehaviour
    {
        private void Reset()
        {
            var col = GetComponent<Collider2D>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            Health health = other.GetComponentInParent<Health>();
            if (health != null)
            {
                health.Kill();
            }
        }
    }
}
