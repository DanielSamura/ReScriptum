using System.Collections.Generic;
using UnityEngine;
using ReScriptum.Combat;

namespace ReScriptum.Player
{
    /// <summary>
    /// Melee attack with a 3-hit combo, straight ahead (left mouse button / gamepad West).
    ///
    /// Every hit is a swing with three phases: windup (nothing hits yet), active (the hit area deals damage),
    /// recovery (cannot attack again yet). Each combo step has its own damage, timing and hit area (see Combo Steps).
    /// A press during a swing is remembered for a short time and starts the next swing as soon as the current one ends.
    /// If the next press comes soon enough after a swing (Combo Reset Time), the combo continues with the next step;
    /// otherwise it starts again from the first. The last step is the finisher: slower, stronger, bigger.
    ///
    /// A hit taken, a dodge or a block cancels the swing and the combo.
    /// After a successful parry (see PlayerBlock) her damage is multiplied for a short time.
    ///
    /// Not here yet: heavy attack, up/down strikes, moving forward during a swing.
    /// The hit detection lives in this script for now; it will be split out if more attackers need it.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader))]
    public class PlayerAttack : MonoBehaviour
    {
        /// <summary>One hit of the combo. Edit the values in the Inspector.</summary>
        [System.Serializable]
        public class ComboStep
        {
            public string name = "Hit";

            [Min(0)] public int damage = 10;

            [Tooltip("How hard the target is pushed back.")]
            public float knockbackForce = 5f;

            [Tooltip("Time before the hit area becomes dangerous.")]
            [Min(0f)] public float windupTime = 0.06f;

            [Tooltip("Time during which the hit area deals damage.")]
            [Min(0.02f)] public float activeTime = 0.08f;

            [Tooltip("Time after the hit during which she cannot attack again.")]
            [Min(0f)] public float recoveryTime = 0.18f;

            [Tooltip("Centre of the hit area relative to the character, for facing right. X is mirrored when facing left.")]
            public Vector2 hitOffset = new Vector2(0.9f, 0f);

            public Vector2 hitSize = new Vector2(1.1f, 1.2f);
        }

        private enum Phase
        {
            Idle,
            Windup,
            Active,
            Recovery
        }

        [Header("Targets")]
        [Tooltip("Layers that can be hit. Set this to the Enemy layer.")]
        [SerializeField] private LayerMask targetLayers;

        [Header("Combo")]
        [Tooltip("If the next attack comes within this many seconds after a swing ended, the combo continues.")]
        [SerializeField, Min(0f)] private float comboResetTime = 0.5f;

        [SerializeField] private ComboStep[] comboSteps =
        {
            new ComboStep
            {
                name = "Slash 1", damage = 8, knockbackForce = 4f,
                windupTime = 0.06f, activeTime = 0.08f, recoveryTime = 0.16f,
                hitOffset = new Vector2(0.9f, 0f), hitSize = new Vector2(1.1f, 1.2f)
            },
            new ComboStep
            {
                name = "Slash 2", damage = 10, knockbackForce = 5f,
                windupTime = 0.06f, activeTime = 0.08f, recoveryTime = 0.18f,
                hitOffset = new Vector2(0.95f, 0.05f), hitSize = new Vector2(1.2f, 1.2f)
            },
            new ComboStep
            {
                name = "Finisher", damage = 16, knockbackForce = 10f,
                windupTime = 0.12f, activeTime = 0.12f, recoveryTime = 0.4f,
                hitOffset = new Vector2(1.1f, 0f), hitSize = new Vector2(1.5f, 1.3f)
            }
        };

        [Header("Input")]
        [Tooltip("How long an early attack press is remembered.")]
        [SerializeField, Min(0f)] private float inputBufferTime = 0.15f;

        [Header("Debug (optional)")]
        [Tooltip("A child object with a sprite that is shown while the hit area is active. Its position and size are set by this script for every step.")]
        [SerializeField] private GameObject attackVisual;

        private PlayerInputReader input;
        private PlayerHurt hurt;     // optional: a hit interrupts the swing
        private PlayerDodge dodge;   // optional: a dodge cancels the swing
        private PlayerBlock block;   // optional: blocking cancels the swing, a parry strengthens it

        private Phase phase = Phase.Idle;
        private float phaseTimer;
        private float bufferCounter;
        private int comboIndex = -1;
        private float lastSwingEndTime = float.NegativeInfinity;
        private readonly HashSet<IDamageable> hitThisSwing = new HashSet<IDamageable>();

        /// <summary>Raised when a swing hits a target. Used for hit-stop, screen shake and similar feedback.</summary>
        public event System.Action<IDamageable> HitLanded;

        /// <summary>True from the start of a swing until its recovery ends.</summary>
        public bool IsAttacking => phase != Phase.Idle;

        /// <summary>True when the hit that was just reported by HitLanded was the last step of the combo.</summary>
        public bool LastHitWasFinisher { get; private set; }

        /// <summary>
        /// Replaces the active weapon combo. A weapon cannot safely be changed halfway through a swing, so
        /// this also clears any in-progress combo and buffered attack input.
        /// </summary>
        public void SetCombo(ComboStep[] steps, Color attackColor)
        {
            if (steps == null || steps.Length == 0)
            {
                Debug.LogWarning($"[PlayerAttack] {name}: tried to equip a weapon without combo steps.", this);
                return;
            }

            comboSteps = steps;
            CancelSwing();
            LastHitWasFinisher = false;

            if (attackVisual != null)
            {
                SpriteRenderer visualSprite = attackVisual.GetComponent<SpriteRenderer>();
                if (visualSprite != null)
                {
                    visualSprite.color = attackColor;
                }
            }
        }

        /// <summary>1 = facing right, -1 = facing left. PlayerController flips the object's X scale.</summary>
        private int Facing => transform.localScale.x < 0f ? -1 : 1;

        private ComboStep CurrentStep => comboSteps[Mathf.Clamp(comboIndex, 0, comboSteps.Length - 1)];

        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            hurt = GetComponent<PlayerHurt>();
            dodge = GetComponent<PlayerDodge>();
            block = GetComponent<PlayerBlock>();

            if (comboSteps == null || comboSteps.Length == 0)
            {
                comboSteps = new[] { new ComboStep() };
            }

            if (attackVisual != null)
            {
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
            CancelSwing();
        }

        private void OnAttackPressed()
        {
            bufferCounter = inputBufferTime;
        }

        private void Update()
        {
            bool interrupted = (hurt != null && hurt.IsStunned)
                               || (dodge != null && dodge.IsDodging)
                               || (block != null && block.IsBlocking);

            if (interrupted)
            {
                // A hit, death, dodge or block interrupts the swing, forgets remembered presses and breaks the combo.
                CancelSwing();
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
                    lastSwingEndTime = Time.time;
                    EnterPhase(Phase.Idle);
                    break;
            }
        }

        private void StartSwing()
        {
            bufferCounter = 0f;
            hitThisSwing.Clear();

            // Continue the combo if the last swing ended recently, otherwise start from the first step.
            bool chainAlive = comboIndex >= 0 && Time.time - lastSwingEndTime <= comboResetTime;
            comboIndex = chainAlive ? (comboIndex + 1) % comboSteps.Length : 0;

            ComboStep step = CurrentStep;
            if (attackVisual != null)
            {
                attackVisual.transform.localPosition = new Vector3(step.hitOffset.x, step.hitOffset.y, 0f);
                attackVisual.transform.localScale = new Vector3(step.hitSize.x, step.hitSize.y, 1f);
            }

            EnterPhase(Phase.Windup);
        }

        private void CancelSwing()
        {
            EnterPhase(Phase.Idle);
            bufferCounter = 0f;
            comboIndex = -1;
        }

        private void EnterPhase(Phase next)
        {
            phase = next;

            switch (next)
            {
                case Phase.Windup:
                    phaseTimer = CurrentStep.windupTime;
                    break;
                case Phase.Active:
                    phaseTimer = CurrentStep.activeTime;
                    break;
                case Phase.Recovery:
                    phaseTimer = CurrentStep.recoveryTime;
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
            ComboStep step = CurrentStep;
            Vector2 center = (Vector2)transform.position + new Vector2(step.hitOffset.x * Facing, step.hitOffset.y);
            Collider2D[] colliders = Physics2D.OverlapBoxAll(center, step.hitSize, 0f, targetLayers);

            foreach (Collider2D col in colliders)
            {
                IDamageable target = col.GetComponentInParent<IDamageable>();

                // Skip things that cannot be damaged and anything already hit by this swing.
                if (target == null || !hitThisSwing.Add(target))
                {
                    continue;
                }

                float multiplier = block != null ? block.DamageMultiplier : 1f;
                int finalDamage = Mathf.RoundToInt(step.damage * multiplier);

                var info = new DamageInfo(finalDamage, new Vector2(Facing, 0f), step.knockbackForce, gameObject);
                target.TakeDamage(info);

                LastHitWasFinisher = comboIndex == comboSteps.Length - 1;
                HitLanded?.Invoke(target);
            }
        }

        private void OnDrawGizmosSelected()
        {
            // Yellow: the hit area of the first step (the current step while playing; red during the active phase).
            if (comboSteps == null || comboSteps.Length == 0)
            {
                return;
            }

            ComboStep step = Application.isPlaying ? CurrentStep : comboSteps[0];
            Gizmos.color = (Application.isPlaying && phase == Phase.Active) ? Color.red : Color.yellow;
            Vector2 center = (Vector2)transform.position + new Vector2(step.hitOffset.x * Facing, step.hitOffset.y);
            Gizmos.DrawWireCube(center, step.hitSize);
        }
    }
}
