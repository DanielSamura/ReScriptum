using System.Collections;
using UnityEngine;
using ReScriptum.Combat;

namespace ReScriptum.Player
{
    /// <summary>
    /// What happens to Eleanor when she is hit: she is pushed back, briefly loses control (stun),
    /// flashes, and when her health runs out she respawns at the start position.
    /// It also draws a simple temporary health bar (this is a test tool until the real UI exists).
    ///
    /// PlayerController and PlayerAttack read IsStunned to ignore input while she is stunned or dead.
    /// How long she is immune after a hit is set on the Health component (Invulnerability Time).
    /// </summary>
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(PlayerInputReader))]
    public class PlayerHurt : MonoBehaviour
    {
        [Header("Hit reaction")]
        [Tooltip("Seconds of lost control after a hit.")]
        [SerializeField, Min(0f)] private float stunTime = 0.25f;

        [Tooltip("Small upward push added to the knockback.")]
        [SerializeField] private float knockbackLift = 3f;

        [Header("Feedback")]
        [Tooltip("Sprite that flashes. If empty, the first SpriteRenderer in the children is used.")]
        [SerializeField] private SpriteRenderer sprite;
        [SerializeField] private Color hitColor = Color.white;
        [SerializeField, Min(0.01f)] private float flashTime = 0.12f;

        [Header("Death")]
        [SerializeField, Min(0.1f)] private float respawnDelay = 1.5f;

        [Header("Debug")]
        [Tooltip("Draw a temporary health bar in the Game view.")]
        [SerializeField] private bool showHealthBar = true;

        /// <summary>True while she is knocked back or dead. Input must be ignored.</summary>
        public bool IsStunned => stunTimer > 0f || health.IsDead;

        private Health health;
        private Rigidbody2D body;
        private PlayerInputReader input;
        private Color baseColor = Color.white;
        private Vector3 spawnPosition;
        private float stunTimer;
        private Coroutine flashRoutine;

        private void Awake()
        {
            health = GetComponent<Health>();
            body = GetComponent<Rigidbody2D>();
            input = GetComponent<PlayerInputReader>();
            spawnPosition = transform.position;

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

        /// <summary>Sets where she comes back after dying. Used by checkpoints.</summary>
        public void SetRespawnPoint(Vector3 position)
        {
            spawnPosition = position;
        }

        private void FixedUpdate()
        {
            if (stunTimer > 0f)
            {
                stunTimer -= Time.fixedDeltaTime;
            }
        }

        private void OnDamaged(DamageInfo info)
        {
            float directionX = Mathf.Abs(info.Direction.x) > 0.01f ? Mathf.Sign(info.Direction.x) : 0f;

            if (info.Blocked)
            {
                // A blocked hit only nudges her: no lift, no stun, no flash. She keeps her guard up.
                body.linearVelocity = new Vector2(directionX * info.KnockbackForce, body.linearVelocity.y);
                return;
            }

            body.linearVelocity = new Vector2(directionX * info.KnockbackForce, knockbackLift);
            stunTimer = stunTime;

            if (sprite != null)
            {
                if (flashRoutine != null)
                {
                    StopCoroutine(flashRoutine);
                }
                flashRoutine = StartCoroutine(FlashRoutine());
            }
        }

        private void OnDied()
        {
            input.SetGameplayInputEnabled(false);
            StartCoroutine(RespawnRoutine());
        }

        private IEnumerator FlashRoutine()
        {
            sprite.color = hitColor;
            yield return new WaitForSeconds(flashTime);
            sprite.color = baseColor;
            flashRoutine = null;
        }

        private IEnumerator RespawnRoutine()
        {
            yield return new WaitForSeconds(respawnDelay);

            transform.position = spawnPosition;
            body.linearVelocity = Vector2.zero;
            stunTimer = 0f;
            health.ResetHealth();
            input.SetGameplayInputEnabled(true);
        }

        private void OnGUI()
        {
            if (!showHealthBar || health == null)
            {
                return;
            }

            var back = new Rect(10f, 100f, 220f, 18f);
            float ratio = Mathf.Clamp01((float)health.Current / health.Max);

            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(back, Texture2D.whiteTexture);

            GUI.color = new Color(0.85f, 0.1f, 0.1f, 1f);
            GUI.DrawTexture(new Rect(back.x, back.y, back.width * ratio, back.height), Texture2D.whiteTexture);

            GUI.color = Color.white;
            GUI.Label(new Rect(back.x, back.y + 20f, back.width, 22f), $"HP {health.Current}/{health.Max}");
        }
    }
}
