using System.Collections;
using UnityEngine;
using ReScriptum.Combat;

namespace ReScriptum.Enemies
{
    /// <summary>
    /// A motionless target for testing attacks. It flashes when hit and writes the hit to the Console.
    /// When its health runs out it disappears and comes back with full health after a short delay.
    /// This is a test tool, not a real enemy: real enemies get their own scripts later.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class TrainingDummy : MonoBehaviour
    {
        [Header("Feedback")]
        [Tooltip("Sprite that flashes. If empty, the first SpriteRenderer found on this object or its children is used.")]
        [SerializeField] private SpriteRenderer sprite;

        [SerializeField] private Color hitColor = new Color(1f, 0.25f, 0.25f, 1f);
        [SerializeField, Min(0.01f)] private float flashTime = 0.1f;

        [Header("Respawn")]
        [SerializeField, Min(0.1f)] private float respawnDelay = 2f;

        private Health health;
        private Collider2D hitCollider;
        private Color baseColor;

        private void Awake()
        {
            health = GetComponent<Health>();
            hitCollider = GetComponent<Collider2D>();

            if (sprite == null)
            {
                sprite = GetComponentInChildren<SpriteRenderer>();
            }

            if (sprite != null)
            {
                baseColor = sprite.color;
            }
        }

        private void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        private void OnDamaged(DamageInfo info)
        {
            Debug.Log($"[Dummy] hit for {info.Amount}, health {health.Current}/{health.Max}");

            if (sprite != null && isActiveAndEnabled)
            {
                StopAllCoroutines();
                StartCoroutine(FlashRoutine());
            }
        }

        private void OnDied()
        {
            Debug.Log("[Dummy] destroyed, will respawn");
            StopAllCoroutines();
            StartCoroutine(RespawnRoutine());
        }

        private IEnumerator FlashRoutine()
        {
            sprite.color = hitColor;
            yield return new WaitForSeconds(flashTime);
            sprite.color = baseColor;
        }

        private IEnumerator RespawnRoutine()
        {
            if (sprite != null)
            {
                sprite.color = hitColor;
            }

            // Short pause so the last hit is visible, then hide the dummy.
            yield return new WaitForSeconds(flashTime);

            if (sprite != null)
            {
                sprite.enabled = false;
            }
            if (hitCollider != null)
            {
                hitCollider.enabled = false;
            }

            yield return new WaitForSeconds(respawnDelay);

            health.ResetHealth();

            if (sprite != null)
            {
                sprite.color = baseColor;
                sprite.enabled = true;
            }
            if (hitCollider != null)
            {
                hitCollider.enabled = true;
            }
        }
    }
}
