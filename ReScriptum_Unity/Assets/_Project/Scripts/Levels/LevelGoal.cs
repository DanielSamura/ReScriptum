using UnityEngine;
using ReScriptum.Player;

namespace ReScriptum.Levels
{
    /// <summary>
    /// The exit of the level. When the player walks into it, the level is completed.
    /// Put it on an object with a Collider 2D that has Is Trigger switched on, inside the level's root object
    /// (the one with LevelManager).
    ///
    /// Optionally the exit can stay closed until every enemy of the level is defeated.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class LevelGoal : MonoBehaviour
    {
        [Tooltip("On: the exit works only after every enemy of the level is defeated.")]
        [SerializeField] private bool requireAllEnemiesDefeated;

        [Tooltip("The level this exit belongs to. If empty, the LevelManager above this object is used, or the one in the scene.")]
        [SerializeField] private LevelManager level;

        private void Reset()
        {
            var col = GetComponent<Collider2D>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void Start()
        {
            if (level == null)
            {
                level = GetComponentInParent<LevelManager>();
            }
            if (level == null)
            {
                level = FindAnyObjectByType<LevelManager>();
            }
            if (level == null)
            {
                Debug.LogWarning($"[Level] {name}: no LevelManager found, so this exit will do nothing.", this);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (level == null || level.IsCompleted)
            {
                return;
            }

            // Only the player can finish the level (an enemy that wanders in does not).
            if (other.GetComponentInParent<PlayerInputReader>() == null)
            {
                return;
            }

            if (requireAllEnemiesDefeated && !level.AllEnemiesDefeated)
            {
                level.ShowMessage("level.blocked");
                return;
            }

            level.Complete();
        }
    }
}
