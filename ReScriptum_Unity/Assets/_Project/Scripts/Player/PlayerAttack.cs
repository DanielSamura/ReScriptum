using System.Collections.Generic;
using UnityEngine;
using ReScriptum.Combat;

namespace ReScriptum.Player
{
    /// <summary>
    /// One simple melee attack, straight ahead (left mouse button / gamepad West).
    /// A swing has three phases: windup (nothing hits yet), active (the hit area deals damage),
    /// recovery (cannot attack again yet). A press during a swing is remembered for a short time
    /// and starts the next swing as soon as the current one ends.
    ///
    /// Not here yet (later steps): combos, heavy attack, up/down strikes, slowing the player during a swing.
    /// The hit detection lives in this script for now; it will be split out when enemies need their own attacks.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader))]
    public class PlayerAttack : MonoBehaviour
    {
        private enum Phase
        {
            Idle,
            Windup,
            Active,
            Recovery
        }

        [Header("Damage")]
        [SerializeField] private int damage = 10;
        [SerializeField] private float knockbackForce = 6f;

        [Tooltip("Layers that can be hit. Set this to the Enemy layer.")]
        [SerializeField] private LayerMask targetLayers;

        [Header("Timing (seconds)")]
        [Tooltip("Time before the hit area becomes dangerous.")]
        [SerializeField, Min(0f)] private float windupTime = 0.08f;

        [Tooltip("Time during which the hit area deals damage.")]
        [SerializeField, Min(0.02f)] private float activeTime = 0.10f;

        [Tooltip("Time after the hit during which a new attack cannot start.")]
        [SerializeField, Min(0f)] private float recoveryTime = 0.20f;

        [Tooltip("How long an early attack press is remembered.")]
        [SerializeField, Min(0f)] private float inputBufferTime = 0.15f;

        [Header("Hit area (in front of the character, for facing right)")]
        [Tooltip("Centre of the hit area relative to the character. X is mirrored automatically when facing left.")]
        [SerializeField] private Vector2 hitOffset = new Vector2(0.9f, 0f);

        [SerializeField] private Vector2 hitSize = new Vector2(1.1f, 1.2f);

        [Header("Debug (optional)")]
        [Tooltip("A child object with a sprite that is shown while the hit area is active. Its position and size are set by this script.")]
        [SerializeField] private GameObject attackVisual;

        private PlayerInputReader input;
        private PlayerHurt hurt;   // optional: a hit interrupts the swing
        private PlayerDodge dodge; // optional: a dodge cancels the swing
        private Phase phase = Phase.Idle;
        private float phaseTimer;
        private float bufferCounter;
        private readonly HashSet<IDamageable> hitThisSwing = new HashSet<IDamageable>();

        /// <summary>Raised when a swing hits a target. Used for hit-stop, screen shake and similar feedback.</summary>
        public event System.Action<IDamageable> HitLanded;

        /// <summary>1 = facing right, -1 = facing left. PlayerController flips the object's X scale.</summary>
        private int Facing => transform.localScale.x < 0f ? -1 : 1;

        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            hurt = GetComponent<PlayerHurt>();
            dodge = GetComponent<PlayerDodge>();

            if (attackVisual != null)
            {
                attackVisual.transform.localPosition = new Vector3(hitOffset.x, hitOffset.y, 0f);
                attackVisual.transform.localScale = new Vector3(hitSize.x, hitSize.y, 1f);
                attackVisual.SetActive(false);
            }
        }

        private void OnEnable()
        {
            input.AttackPressed += OnAttackPressed;
        }

        private void OnDisable()
        {
            input.AttackPressed -= OnAttackPressed;
            EnterPhase(Phase.Idle);
            bufferCounter = 0f;
        }

        private void OnAttackPressed()
        {
            bufferCounter = inputBufferTime;
        }

        private void Update()
        {
            if ((hurt != null && hurt.IsStunned) || (dodge != null && dodge.IsDodging))
            {
                // A hit, death or dodge interrupts the swing and forgets remembered presses.
                bufferCounter = 0f;
                if (phase != Phase.Idle)
                {
                    EnterPhase(Phase.Idle);
                }
                return;
            }

            float dt = Time.deltaTime;
            bufferCounter = Mathf.Max(0f, bufferCounter - dt);

            if (phase == Phase.Idle)
            {
                if (bufferCounter > 0f)
                {
                    StartSwing();
                }
                return;
            }

            phaseTimer -= dt;

            if (phase == Phase.Active)
            {
                DetectHits();
            }

            if (phaseTimer > 0f)
            {
                return;
            }

            switch (phase)
            {
                case Phase.Windup:
                    EnterPhase(Phase.Active);
                    break;
                case Phase.Active:
                    EnterPhase(Phase.Recovery);
                    break;
                case Phase.Recovery:
                    EnterPhase(Phase.Idle);
                    break;
            }
        }

        private void StartSwing()
        {
            bufferCounter = 0f;
            hitThisSwing.Clear();
            EnterPhase(Phase.Windup);
        }

        private void EnterPhase(Phase next)
        {
            phase = next;

            switch (next)
            {
                case Phase.Windup:
                    phaseTimer = windupTime;
                    break;
                case Phase.Active:
                    phaseTimer = activeTime;
                    break;
                case Phase.Recovery:
                    phaseTimer = recoveryTime;
                    break;
                default:
                    phaseTimer = 0f;
                    break;
            }

            if (attackVisual != null)
            {
                attackVisual.SetActive(next == Phase.Active);
            }
        }

        private void DetectHits()
        {
            Vector2 center = (Vector2)transform.position + new Vector2(hitOffset.x * Facing, hitOffset.y);
            Collider2D[] colliders = Physics2D.OverlapBoxAll(center, hitSize, 0f, targetLayers);

            foreach (Collider2D col in colliders)
            {
                IDamageable target = col.GetComponentInParent<IDamageable>();

                // Skip things that cannot be damaged and anything already hit by this swing.
                if (target == null || !hitThisSwing.Add(target))
                {
                    continue;
                }

                var info = new DamageInfo(damage, new Vector2(Facing, 0f), knockbackForce, gameObject);
                target.TakeDamage(info);
                HitLanded?.Invoke(target);
            }
        }

        private void OnDrawGizmosSelected()
        {
            // Shows the hit area in the Scene view (yellow while idle, red during the active phase).
            Gizmos.color = (Application.isPlaying && phase == Phase.Active) ? Color.red : Color.yellow;
            Vector2 center = (Vector2)transform.position + new Vector2(hitOffset.x * Facing, hitOffset.y);
            Gizmos.DrawWireCube(center, hitSize);
        }
    }
}
