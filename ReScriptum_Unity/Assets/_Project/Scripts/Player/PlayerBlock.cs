using System;
using UnityEngine;
using ReScriptum.Combat;

namespace ReScriptum.Player
{
    /// <summary>
    /// Block and parry (right mouse button / gamepad left trigger).
    ///  - Hold to block: hits from the FRONT are mostly absorbed (little damage, little push, no stun),
    ///    but she moves slowly and cannot attack or jump. Hits from behind are not blocked.
    ///  - Parry: a hit that lands in the first moments of a block (the parry window) does no damage at all,
    ///    stuns the attacker for a long time and makes her next attacks stronger for a while.
    ///    The parry window opens only once per cooldown, so tapping block over and over does not work.
    ///
    /// Blocking ends when she is hit from behind and stunned, dodges, crouches or leaves the ground.
    /// The hit is changed through Health.IncomingDamageFilter; the attacker is told through IParryable.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader))]
    [RequireComponent(typeof(GroundSensor))]
    [RequireComponent(typeof(Health))]
    public class PlayerBlock : MonoBehaviour
    {
        [Header("Block")]
        [Tooltip("Share of the damage that still gets through a block (0.25 = 75% is absorbed). At least 1 point always gets through.")]
        [SerializeField, Range(0f, 1f)] private float blockedDamageShare = 0.25f;

        [Tooltip("Share of the knockback that still pushes her during a block.")]
        [SerializeField, Range(0f, 1f)] private float blockedKnockbackShare = 0.3f;

        [Tooltip("Running speed while blocking (0.35 = 35% of normal).")]
        [SerializeField, Range(0f, 1f)] private float moveSpeedMultiplier = 0.35f;

        [Header("Parry")]
        [Tooltip("Seconds at the start of a block during which a hit is parried.")]
        [SerializeField, Min(0.05f)] private float parryWindow = 0.2f;

        [Tooltip("Minimum seconds between two parry windows.")]
        [SerializeField, Min(0f)] private float parryCooldown = 0.6f;

        [Tooltip("After a parry, her attacks are stronger for this many seconds.")]
        [SerializeField, Min(0f)] private float counterTime = 1.5f;

        [SerializeField, Min(1f)] private float counterDamageMultiplier = 1.5f;

        [Header("Shield visual (optional)")]
        [Tooltip("A child object with a sprite shown while blocking. Its position and size are set by this script.")]
        [SerializeField] private GameObject shieldVisual;
        [SerializeField] private Vector2 shieldOffset = new Vector2(0.6f, 0f);
        [SerializeField] private Vector2 shieldSize = new Vector2(0.25f, 1.6f);
        [SerializeField] private Color blockColor = new Color(0.55f, 0.75f, 1f, 0.6f);
        [Tooltip("Colour while the parry window is open: this is the moment to be hit.")]
        [SerializeField] private Color parryColor = new Color(1f, 1f, 1f, 0.9f);

        [Header("Debug")]
        [SerializeField] private bool logBlock;

        /// <summary>True while the guard is up.</summary>
        public bool IsBlocking { get; private set; }

        /// <summary>True during the first moments of a block, when a hit is parried.</summary>
        public bool InParryWindow => IsBlocking && parryTimer > 0f;

        /// <summary>Running speed multiplier: below 1 while blocking.</summary>
        public float SpeedMultiplier => IsBlocking ? moveSpeedMultiplier : 1f;

        /// <summary>Damage multiplier for her attacks: above 1 for a while after a successful parry.</summary>
        public float DamageMultiplier => counterTimer > 0f ? counterDamageMultiplier : 1f;

        /// <summary>Raised when a hit is parried.</summary>
        public event Action Parried;

        /// <summary>Raised when a hit is blocked (not parried).</summary>
        public event Action HitBlocked;

        private PlayerInputReader input;
        private GroundSensor groundSensor;
        private Health health;
        private PlayerHurt hurt;     // optional
        private PlayerDodge dodge;   // optional
        private PlayerCrouch crouch; // optional
        private SpriteRenderer shieldRenderer;

        private float parryTimer;
        private float parryCooldownTimer;
        private float counterTimer;

        private int Facing => transform.localScale.x < 0f ? -1 : 1;

        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            groundSensor = GetComponent<GroundSensor>();
            health = GetComponent<Health>();
            hurt = GetComponent<PlayerHurt>();
            dodge = GetComponent<PlayerDodge>();
            crouch = GetComponent<PlayerCrouch>();

            if (shieldVisual != null)
            {
                shieldRenderer = shieldVisual.GetComponent<SpriteRenderer>();
                shieldVisual.transform.localPosition = new Vector3(shieldOffset.x, shieldOffset.y, 0f);
                shieldVisual.transform.localScale = new Vector3(shieldSize.x, shieldSize.y, 1f);
                shieldVisual.SetActive(false);
            }
        }

        private void OnEnable()
        {
            health.IncomingDamageFilter = FilterIncoming;
        }

        private void OnDisable()
        {
            health.IncomingDamageFilter = null;
            EndBlock();
            counterTimer = 0f;
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;

            if (parryTimer > 0f)
            {
                parryTimer -= dt;
            }
            if (parryCooldownTimer > 0f)
            {
                parryCooldownTimer -= dt;
            }
            if (counterTimer > 0f)
            {
                counterTimer -= dt;
            }

            bool wantsBlock = input.BlockHeld && CanBlock();

            if (wantsBlock && !IsBlocking)
            {
                StartBlock();
            }
            else if (!wantsBlock && IsBlocking)
            {
                EndBlock();
            }

            UpdateShield();
        }

        private bool CanBlock()
        {
            return groundSensor.IsGrounded
                   && (hurt == null || !hurt.IsStunned)
                   && (dodge == null || !dodge.IsDodging)
                   && (crouch == null || crouch.CanJump); // CanJump is true only while standing
        }

        private void StartBlock()
        {
            IsBlocking = true;

            if (parryCooldownTimer <= 0f)
            {
                parryTimer = parryWindow;
                parryCooldownTimer = parryCooldown;
            }

            if (logBlock)
            {
                Debug.Log($"[Block] guard up, parry window {(parryTimer > 0f ? "open" : "not available (cooldown)")}");
            }
        }

        private void EndBlock()
        {
            if (!IsBlocking)
            {
                return;
            }

            IsBlocking = false;
            parryTimer = 0f;

            if (shieldVisual != null)
            {
                shieldVisual.SetActive(false);
            }

            if (logBlock)
            {
                Debug.Log("[Block] guard down");
            }
        }

        /// <summary>Called by Health for every hit before it is applied. Returns the hit that should really land.</summary>
        private DamageInfo FilterIncoming(DamageInfo info)
        {
            if (!IsBlocking || info.Blocked)
            {
                return info;
            }

            // Direction points from the attacker toward Eleanor, so a hit from the front goes against her facing.
            bool fromFront = info.Direction.x * Facing <= 0f;
            if (!fromFront)
            {
                return info;
            }

            if (InParryWindow)
            {
                Parry(info);
                return new DamageInfo(0, info.Direction, 0f, info.Source); // cancelled completely
            }

            int reduced = Mathf.Max(1, Mathf.RoundToInt(info.Amount * blockedDamageShare));

            if (logBlock)
            {
                Debug.Log($"[Block] blocked: {info.Amount} -> {reduced}");
            }

            HitBlocked?.Invoke();
            return info.AsBlocked(reduced, info.KnockbackForce * blockedKnockbackShare);
        }

        private void Parry(DamageInfo info)
        {
            parryTimer = 0f;
            counterTimer = counterTime;

            if (logBlock)
            {
                Debug.Log("[Block] PARRY");
            }

            if (info.Source != null)
            {
                IParryable attacker = info.Source.GetComponentInParent<IParryable>();
                if (attacker != null)
                {
                    attacker.OnParried(info);
                }
            }

            Parried?.Invoke();
        }

        private void UpdateShield()
        {
            if (shieldVisual == null)
            {
                return;
            }

            shieldVisual.SetActive(IsBlocking);

            if (IsBlocking && shieldRenderer != null)
            {
                shieldRenderer.color = InParryWindow ? parryColor : blockColor;
            }
        }
    }
}
