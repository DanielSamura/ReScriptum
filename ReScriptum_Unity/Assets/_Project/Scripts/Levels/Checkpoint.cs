using UnityEngine;
using ReScriptum.Player;

namespace ReScriptum.Levels
{
    /// <summary>
    /// A checkpoint. When Eleanor touches it, she will come back here instead of at the start if she dies.
    /// Put it on an object with a Collider 2D that has Is Trigger switched on.
    /// Enemies she already defeated stay defeated: only she is moved back.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Checkpoint : MonoBehaviour
    {
        [Tooltip("Where she appears. If empty, this object's position is used.")]
        [SerializeField] private Transform respawnPoint;

        [Tooltip("Sprite that changes colour once the checkpoint is reached (optional).")]
        [SerializeField] private SpriteRenderer sprite;

        [SerializeField] private Color activeColor = new Color(0.4f, 1f, 0.6f, 0.55f);

        [SerializeField] private bool logCheckpoint = true;

        private bool reached;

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
            if (reached)
            {
                return;
            }

            PlayerHurt hurt = other.GetComponentInParent<PlayerHurt>();
            if (hurt == null)
            {
                return;
            }

            Vector3 point = respawnPoint != null ? respawnPoint.position : transform.position;
            hurt.SetRespawnPoint(point);
            reached = true;

            if (sprite != null)
            {
                sprite.color = activeColor;
            }

            if (logCheckpoint)
            {
                Debug.Log($"[Checkpoint] {name} reached, respawn point set to {point}");
            }
        }
    }
}
