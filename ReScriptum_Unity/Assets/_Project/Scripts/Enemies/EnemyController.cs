using System.Collections;
using UnityEngine;
using ReScriptum.Combat;

namespace ReScriptum.Enemies
{
    /// <summary>
    /// A melee enemy: patrols around its start point, notices the player, chases her,
    /// and attacks with a clear warning (windup colour) before the hit.
    /// Behaviour: Patrol -> Chase -> Windup -> Strike -> Recovery -> Chase ...
    /// A hit pushes it back and interrupts whatever it was doing (Stagger).
    /// When its health runs out it disappears and respawns at its start point (handy for testing).
    ///
    /// Parry: when the player parries its attack it is stunned for a long time, an opening for a counter-attack.
    ///
    /// Reaching a higher platform: if the player is above and there is a ceiling over the enemy, it first walks out
    /// from under it (to the nearest side with free space) and only then jumps.
    ///
    /// Memory: when it loses sight of the player it keeps hunting for a while, going to the last place it saw her,
    /// and only then gives up and returns to patrolling.
    ///
    /// Getting around: while chasing it can jump over low walls, jump up to a platform the player
    /// stands on (if within reach) and jump across short gaps. It crouches to walk under low ceilings
    /// and stays crouched until there is room to stand. It never attacks while crouched or in the air.
    ///
    /// The player is found by the "Player" tag. Walls, ledges and ceilings are detected with short rays
    /// against the Ground Layers, so the enemy turns around instead of falling off platforms.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CapsuleCollider2D))]
    [RequireComponent(typeof(Health))]
    public class EnemyController : MonoBehaviour, IParryable
    {
        // Horizontal distance at which the enemy counts as having reached the last known position.
        private const float ArriveDistance = 0.4f;

        private enum State
        {
            Patrol,
            Chase,
            Windup,
            Strike,
            Recovery,
            Stagger,
            Dead
        }

        [Header("Movement")]
        [SerializeField, Min(0f)] private float patrolSpeed = 1.5f;
        [SerializeField, Min(0f)] private float chaseSpeed = 3.5f;

        [Tooltip("How far from the start point the enemy walks while patrolling (each side).")]
        [SerializeField, Min(0f)] private float patrolRange = 3f;

        [Tooltip("Seconds the enemy stands still after turning around.")]
        [SerializeField, Min(0f)] private float turnPause = 0.6f;

        [SerializeField] private float gravityScale = 3f;

        [Header("Jump")]
        [SerializeField] private bool canJump = true;

        [Tooltip("How high the enemy can jump.")]
        [SerializeField, Min(0.5f)] private float jumpHeight = 2.5f;

        [Tooltip("Minimum seconds between jumps, so it does not hop non-stop.")]
        [SerializeField, Min(0f)] private float jumpCooldown = 0.8f;

        [Tooltip("Jumps up toward a player who is at least this much higher than the enemy.")]
        [SerializeField, Min(0f)] private float jumpUpMinHeight = 0.9f;

        [Tooltip("...and not farther away horizontally than this.")]
        [SerializeField, Min(0f)] private float jumpUpMaxDistance = 3f;

        [Tooltip("Widest gap the enemy tries to jump across (it only jumps if it sees ground on the other side).")]
        [SerializeField, Min(0f)] private float maxGapJump = 2.5f;

        [Header("Crouch")]
        [SerializeField] private bool canCrouch = true;

        [Tooltip("Collider height while crouching. The standing height is read from the collider.")]
        [SerializeField, Min(0.3f)] private float crouchHeight = 0.9f;

        [Tooltip("Speed multiplier while crouched.")]
        [SerializeField, Range(0.1f, 1f)] private float crouchSpeedMultiplier = 0.5f;

        [Tooltip("How far ahead the enemy looks for a low ceiling.")]
        [SerializeField, Min(0.05f)] private float ceilingLookAhead = 0.35f;

        [Tooltip("The child object with the sprite (Visual). It is shortened together with the collider.")]
        [SerializeField] private Transform visual;

        [Tooltip("Write to the Console every time the enemy crouches or stands up. For testing.")]
        [SerializeField] private bool logCrouch;

        [Header("Detection")]
        [Tooltip("Horizontal distance at which the enemy notices the player.")]
        [SerializeField, Min(0f)] private float detectRange = 6f;

        [Tooltip("The enemy stops chasing when the player is farther than this.")]
        [SerializeField, Min(0f)] private float loseRange = 9f;

        [Tooltip("Largest height difference at which the enemy can still ATTACK the player.")]
        [SerializeField, Min(0f)] private float verticalTolerance = 1.5f;

        [Tooltip("How far above or below the enemy it can still NOTICE the player. Larger than the attack height, so it sees you on platforms.")]
        [SerializeField, Min(0f)] private float sightHeight = 4f;

        [Tooltip("Seconds the enemy keeps hunting after it loses sight of the player. It goes to the last place it saw her.")]
        [SerializeField, Min(0f)] private float memoryTime = 5f;

        [Header("Environment checks")]
        [Tooltip("Layers that count as ground, walls and ceilings. Set this to the Ground layer. If it is Nothing, the enemy will not walk.")]
        [SerializeField] private LayerMask groundLayers;

        [Tooltip("How far past the body the wall check looks.")]
        [SerializeField, Min(0.01f)] private float wallCheckDistance = 0.15f;

        [Tooltip("How far below the feet there must be ground in front of the enemy, otherwise it sees a ledge.")]
        [SerializeField, Min(0.1f)] private float ledgeDropDistance = 0.4f;

        [Header("Attack")]
        [Tooltip("Horizontal distance at which the enemy starts an attack.")]
        [SerializeField, Min(0.1f)] private float attackRange = 1.4f;
        [SerializeField] private int damage = 10;
        [SerializeField] private float knockbackForce = 7f;

        [Tooltip("Layers that can be hit. Set this to the Player layer.")]
        [SerializeField] private LayerMask targetLayers;

        [Tooltip("Warning time before the hit. This is the player's window to dodge or get away.")]
        [SerializeField, Min(0.05f)] private float windupTime = 0.45f;

        [Tooltip("Time during which the hit area is dangerous.")]
        [SerializeField, Min(0.02f)] private float strikeTime = 0.12f;

        [Tooltip("Time after the hit during which the enemy is open to a counter-attack.")]
        [SerializeField, Min(0f)] private float recoveryTime = 0.6f;

        [Tooltip("Centre of the hit area for facing right. X is mirrored automatically.")]
        [SerializeField] private Vector2 hitOffset = new Vector2(0.9f, 0f);
        [SerializeField] private Vector2 hitSize = new Vector2(1.2f, 1.2f);

        [Header("Getting hit")]
        [SerializeField, Min(0f)] private float staggerTime = 0.3f;
        [SerializeField] private float knockbackLift = 2f;

        [Tooltip("How fast the knockback speed fades out (units per second squared).")]
        [SerializeField, Min(0f)] private float knockbackDeceleration = 20f;

        [SerializeField, Min(0.5f)] private float respawnDelay = 3f;

        [Tooltip("On: the enemy comes back after respawn delay (good for testing). Off: it stays defeated (use this in levels).")]
        [SerializeField] private bool respawnAfterDeath = true;

        [Tooltip("How long the enemy is stunned after the player parries its attack. This is the counter-attack window.")]
        [SerializeField, Min(0.2f)] private float parryStaggerTime = 1f;

        [Tooltip("Colour of the enemy while it is stunned by a parry.")]
        [SerializeField] private Color parryColor = new Color(0.3f, 0.9f, 1f, 1f);

        [Header("Feedback")]
        [Tooltip("Sprite that changes colour. If empty, the first SpriteRenderer in the children is used.")]
        [SerializeField] private SpriteRenderer sprite;
        [SerializeField] private Color hitColor = new Color(1f, 1f, 1f, 1f);
        [SerializeField] private Color windupColor = new Color(1f, 0.7f, 0.1f, 1f);
        [SerializeField] private Color strikeColor = new Color(1f, 0.15f, 0.1f, 1f);
        [SerializeField, Min(0.01f)] private float flashTime = 0.1f;

        private Rigidbody2D body;
        private CapsuleCollider2D bodyCollider;
        private Health health;
        private Transform target;
        private Health targetHealth;

        private State state;
        private float stateTimer;
        private Vector2 startPosition;
        private int patrolDirection = 1;
        private float turnPauseTimer;
        private bool hitThisStrike;
        private bool parried;
        private Color baseColor = Color.white;
        private Coroutine flashRoutine;

        private Vector2 lastKnownPosition;
        private float memoryTimer;

        private float jumpSpeed;
        private float jumpCooldownTimer;
        private bool isCrouching;
        private Vector2 standSize;
        private Vector2 standOffset;
        private Vector3 visualStandScale;
        private Vector3 visualStandPosition;

        /// <summary>1 = facing right, -1 = facing left (the object's X scale is flipped).</summary>
        private int Facing => transform.localScale.x < 0f ? -1 : 1;

        private bool TargetAlive => target != null && (targetHealth == null || !targetHealth.IsDead);

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            bodyCollider = GetComponent<CapsuleCollider2D>();
            health = GetComponent<Health>();
            startPosition = transform.position;

            if (sprite == null)
            {
                sprite = GetComponentInChildren<SpriteRenderer>();
            }

            if (sprite != null)
            {
                baseColor = sprite.color;
            }

            body.freezeRotation = true;
            body.gravityScale = gravityScale;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            // Zero friction: the enemy does not stick to walls. Speed is controlled by this script.
            bodyCollider.sharedMaterial = new PhysicsMaterial2D("EnemyNoFriction") { friction = 0f, bounciness = 0f };

            // Same physics as the player's jump: speed needed to reach the wanted height.
            jumpSpeed = Mathf.Sqrt(2f * Mathf.Abs(Physics2D.gravity.y) * gravityScale * jumpHeight);

            // If the Visual field was left empty, use the sprite's own child object (never the root itself).
            if (visual == null && sprite != null && sprite.transform != transform)
            {
                visual = sprite.transform;
            }

            if (visual == null && canCrouch)
            {
                Debug.LogWarning($"[Enemy] {name}: Visual is not set, so the sprite will not get shorter when the enemy crouches.", this);
            }

            standSize = bodyCollider.size;
            standOffset = bodyCollider.offset;
            if (visual != null)
            {
                visualStandScale = visual.localScale;
                visualStandPosition = visual.localPosition;
            }

            if (groundLayers.value == 0)
            {
                Debug.LogWarning($"[Enemy] {name}: Ground Layers is empty. Set it to the Ground layer, otherwise the enemy will not walk.", this);
            }
        }

        private void Start()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                target = player.transform;
                targetHealth = player.GetComponent<Health>();
            }
            else
            {
                Debug.LogWarning($"[Enemy] {name}: no object with the Player tag found. The enemy will only patrol.", this);
            }

            EnterState(State.Patrol);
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

        private void FixedUpdate()
        {
            if (state == State.Dead)
            {
                return;
            }

            float dt = Time.fixedDeltaTime;
            jumpCooldownTimer -= dt;

            switch (state)
            {
                case State.Patrol:
                    UpdatePatrol(dt);
                    break;

                case State.Chase:
                    UpdateChase();
                    break;

                case State.Windup:
                    StopMoving();
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        EnterState(State.Strike);
                    }
                    break;

                case State.Strike:
                    StopMoving();
                    DetectHit();
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        EnterState(State.Recovery);
                    }
                    break;

                case State.Recovery:
                    StopMoving();
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        EnterState(State.Chase);
                    }
                    break;

                case State.Stagger:
                    SetVelocityX(Mathf.MoveTowards(body.linearVelocity.x, 0f, knockbackDeceleration * dt));
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        EnterState(State.Chase);
                    }
                    break;
            }
        }

        // ---------- States ----------

        private void UpdatePatrol(float dt)
        {
            if (CanSeeTarget())
            {
                EnterState(State.Chase);
                return;
            }

            // In the air (just respawned, or fell): do nothing until we land.
            if (!IsGrounded())
            {
                return;
            }

            if (turnPauseTimer > 0f)
            {
                turnPauseTimer -= dt;
                StopMoving();
                return;
            }

            // Look the way we walk BEFORE the checks below, which look in the facing direction.
            Face(patrolDirection);
            UpdateCrouch();

            bool beyondRange = (transform.position.x - startPosition.x) * patrolDirection > patrolRange;
            if (beyondRange || WallAhead() || LedgeAhead())
            {
                patrolDirection = -patrolDirection;
                Face(patrolDirection);
                turnPauseTimer = turnPause;
                StopMoving();
                return;
            }

            SetVelocityX(patrolDirection * patrolSpeed * CrouchSpeedFactor());
        }

        private void UpdateChase()
        {
            if (!TargetAlive)
            {
                EnterState(State.Patrol);
                return;
            }

            // Does the enemy see the player right now? If yes, it refreshes what it remembers.
            Vector2 toTarget = target.position - transform.position;
            bool sees = Mathf.Abs(toTarget.x) <= loseRange && Mathf.Abs(toTarget.y) <= sightHeight;

            if (sees)
            {
                lastKnownPosition = target.position;
                memoryTimer = memoryTime;
            }
            else
            {
                memoryTimer -= Time.fixedDeltaTime;
                if (memoryTimer <= 0f)
                {
                    EnterState(State.Patrol);
                    return;
                }
            }

            // From here on the enemy acts on what it knows: the player's real position while it sees her,
            // the last place it saw her otherwise.
            float dx = lastKnownPosition.x - transform.position.x;
            float dy = lastKnownPosition.y - transform.position.y;
            bool arrived = Mathf.Abs(dx) <= ArriveDistance;
            int direction = dx >= 0f ? 1 : -1;

            if (!arrived)
            {
                Face(direction);
            }

            // In the air (jumping or falling): keep heading toward the goal, no other decisions.
            if (!IsGrounded())
            {
                SetVelocityX(arrived ? 0f : direction * chaseSpeed);
                return;
            }

            UpdateCrouch();

            bool inAttackRange = sees && Mathf.Abs(dx) <= attackRange && Mathf.Abs(dy) <= verticalTolerance;
            if (inAttackRange && !isCrouching)
            {
                EnterState(State.Windup);
                return;
            }

            // The player is higher and within reach, but a ceiling is over the enemy: a jump straight up would
            // hit it. Walk out from under it first, toward the nearest side with free space.
            bool playerIsHigher = canJump && dy >= jumpUpMinHeight && dy <= jumpHeight + 0.3f;
            if (playerIsHigher)
            {
                int exitDirection = FindExitDirection(direction);
                if (exitDirection != 0)
                {
                    Face(exitDirection);
                    if (WallAhead() || LedgeAhead())
                    {
                        StopMoving();
                    }
                    else
                    {
                        SetVelocityX(exitDirection * chaseSpeed * CrouchSpeedFactor());
                    }
                    return;
                }
            }

            bool wall = WallAhead();
            bool ledge = LedgeAhead();

            // Wall and gap jumps only make sense while still travelling; a jump up to a platform can happen on the spot.
            if (TryJump(direction, dx, dy, wall && !arrived, ledge && !arrived))
            {
                return;
            }

            // Standing on the last known spot, or blocked: wait and look around until the memory runs out.
            if (arrived || wall || ledge)
            {
                StopMoving();
            }
            else
            {
                SetVelocityX(direction * chaseSpeed * CrouchSpeedFactor());
            }
        }

        private void EnterState(State next)
        {
            state = next;

            if (next != State.Stagger)
            {
                parried = false;
            }

            switch (next)
            {
                case State.Windup:
                    stateTimer = windupTime;
                    break;
                case State.Strike:
                    stateTimer = strikeTime;
                    hitThisStrike = false;
                    break;
                case State.Recovery:
                    stateTimer = recoveryTime;
                    break;
                case State.Stagger:
                    stateTimer = staggerTime;
                    break;
                case State.Chase:
                    // A new chase starts with a fresh memory of where the player is.
                    stateTimer = 0f;
                    if (target != null)
                    {
                        lastKnownPosition = target.position;
                    }
                    memoryTimer = memoryTime;
                    break;
                default:
                    stateTimer = 0f;
                    break;
            }

            ApplyStateColor();
        }

        private void DetectHit()
        {
            if (hitThisStrike)
            {
                return;
            }

            Vector2 center = (Vector2)transform.position + new Vector2(hitOffset.x * Facing, hitOffset.y);
            Collider2D[] colliders = Physics2D.OverlapBoxAll(center, hitSize, 0f, targetLayers);

            foreach (Collider2D col in colliders)
            {
                IDamageable victim = col.GetComponentInParent<IDamageable>();
                if (victim == null)
                {
                    continue;
                }

                victim.TakeDamage(new DamageInfo(damage, new Vector2(Facing, 0f), knockbackForce, gameObject));
                hitThisStrike = true;
                break;
            }
        }

        // ---------- Jump ----------

        /// <summary>Decides whether to jump right now. Only while standing on the ground, not crouched, and off cooldown.</summary>
        private bool TryJump(int direction, float dx, float dy, bool wall, bool ledge)
        {
            if (!canJump || jumpCooldownTimer > 0f || isCrouching)
            {
                return false;
            }

            // 1. A wall in the way that is low enough to jump over.
            if (wall && WallIsJumpable())
            {
                Jump(direction);
                return true;
            }

            // 2. The player stands on something higher, and it is within reach.
            if (dy >= jumpUpMinHeight && dy <= jumpHeight + 0.3f && Mathf.Abs(dx) <= jumpUpMaxDistance)
            {
                Jump(direction);
                return true;
            }

            // 3. A gap in the way, with ground on the other side.
            if (ledge && GapIsJumpable())
            {
                Jump(direction);
                return true;
            }

            return false;
        }

        private void Jump(int direction)
        {
            body.linearVelocity = new Vector2(direction * chaseSpeed, jumpSpeed);
            jumpCooldownTimer = jumpCooldown;
        }

        /// <summary>True when the space just above jump height is free, so a jump would clear the wall.</summary>
        private bool WallIsJumpable()
        {
            Bounds b = bodyCollider.bounds;
            var origin = new Vector2(b.center.x, b.min.y + jumpHeight * 0.75f);
            float distance = b.extents.x + 0.4f;
            return Physics2D.Raycast(origin, new Vector2(Facing, 0f), distance, groundLayers).collider == null;
        }

        /// <summary>True when there is ground on the far side of the gap, within the maximum gap width.</summary>
        private bool GapIsJumpable()
        {
            Bounds b = bodyCollider.bounds;
            var origin = new Vector2(b.center.x + Facing * (b.extents.x + maxGapJump), b.min.y + 1f);
            return Physics2D.Raycast(origin, Vector2.down, 3f, groundLayers).collider != null;
        }

        /// <summary>
        /// Is something solid above this x position, within jump reach? Checks the middle and both sides of the body,
        /// so a spot right next to a platform edge counts as blocked until the whole body is clear of it.
        /// </summary>
        private bool BlockedAbove(float x)
        {
            Bounds b = bodyCollider.bounds;
            float originY = b.min.y + crouchHeight * 0.5f;
            float reach = jumpHeight + 0.7f;
            float side = b.extents.x;

            return RayUpHits(x - side, originY, reach)
                   || RayUpHits(x, originY, reach)
                   || RayUpHits(x + side, originY, reach);
        }

        private bool RayUpHits(float x, float y, float length)
        {
            return Physics2D.Raycast(new Vector2(x, y), Vector2.up, length, groundLayers).collider != null;
        }

        /// <summary>
        /// 0 = nothing blocks a jump straight up from here.
        /// Otherwise -1 or 1: the direction of the nearest spot with free space above (the preferred side wins a tie).
        /// </summary>
        private int FindExitDirection(int preferred)
        {
            float x = bodyCollider.bounds.center.x;

            if (!BlockedAbove(x))
            {
                return 0;
            }

            for (int step = 1; step <= 12; step++)
            {
                float offset = step * 0.5f;
                bool rightClear = !BlockedAbove(x + offset);
                bool leftClear = !BlockedAbove(x - offset);

                if (rightClear && leftClear)
                {
                    return preferred;
                }
                if (rightClear)
                {
                    return 1;
                }
                if (leftClear)
                {
                    return -1;
                }
            }

            // Nothing free nearby: keep going toward the player.
            return preferred;
        }

        // ---------- Crouch ----------

        private float CrouchSpeedFactor()
        {
            return isCrouching ? crouchSpeedMultiplier : 1f;
        }

        /// <summary>Crouches when only the upper part of the body would hit something ahead; stands up when there is room.</summary>
        private void UpdateCrouch()
        {
            if (!canCrouch)
            {
                return;
            }

            bool lowCeiling = LowCeilingAhead();

            if (!isCrouching)
            {
                if (lowCeiling)
                {
                    SetCrouch(true);
                }
            }
            else if (!lowCeiling && CanStandUp())
            {
                SetCrouch(false);
            }
        }

        /// <summary>
        /// An obstacle ahead that blocks only the part of the body that exists while standing.
        /// Two rays: one at crouched-body height (a real wall if it hits), one in the upper part (a low ceiling if only it hits).
        /// </summary>
        private bool LowCeilingAhead()
        {
            Bounds b = bodyCollider.bounds;
            float feetY = b.min.y;
            float lowRayY = feetY + crouchHeight * 0.5f;
            float highRayY = feetY + (crouchHeight + standSize.y) * 0.5f;
            float distance = b.extents.x + ceilingLookAhead;
            var direction = new Vector2(Facing, 0f);

            bool lowHit = Physics2D.Raycast(new Vector2(b.center.x, lowRayY), direction, distance, groundLayers).collider != null;
            bool highHit = Physics2D.Raycast(new Vector2(b.center.x, highRayY), direction, distance, groundLayers).collider != null;

            return !lowHit && highHit;
        }

        /// <summary>Is the space between the crouched head and the standing head free?</summary>
        private bool CanStandUp()
        {
            Bounds b = bodyCollider.bounds;
            float lowTop = b.min.y + crouchHeight;
            float standTop = b.min.y + standSize.y;

            // Slightly smaller than the free space so floors and walls that only touch do not count.
            float height = standTop - lowTop - 0.05f;
            if (height <= 0f)
            {
                return true;
            }

            var center = new Vector2(b.center.x, lowTop + 0.025f + height * 0.5f);
            var size = new Vector2(Mathf.Max(0.1f, b.size.x - 0.1f), height);
            return Physics2D.OverlapBox(center, size, 0f, groundLayers) == null;
        }

        private void SetCrouch(bool low)
        {
            if (isCrouching == low)
            {
                return;
            }

            isCrouching = low;

            if (logCrouch)
            {
                Debug.Log($"[Enemy] {name} {(low ? "crouches" : "stands up")} (collider height {(low ? crouchHeight : standSize.y)})");
            }

            if (low)
            {
                float feetLocalY = standOffset.y - standSize.y * 0.5f;
                float lowCenterY = feetLocalY + crouchHeight * 0.5f;

                bodyCollider.size = new Vector2(standSize.x, crouchHeight);
                bodyCollider.offset = new Vector2(standOffset.x, lowCenterY);

                if (visual != null)
                {
                    float scaleFactor = crouchHeight / standSize.y;
                    visual.localScale = new Vector3(visualStandScale.x, visualStandScale.y * scaleFactor, visualStandScale.z);
                    visual.localPosition = visualStandPosition + new Vector3(0f, lowCenterY - standOffset.y, 0f);
                }
            }
            else
            {
                bodyCollider.size = standSize;
                bodyCollider.offset = standOffset;

                if (visual != null)
                {
                    visual.localScale = visualStandScale;
                    visual.localPosition = visualStandPosition;
                }
            }
        }

        // ---------- Reactions ----------

        private void OnDamaged(DamageInfo info)
        {
            if (state == State.Dead)
            {
                return;
            }

            float directionX = Mathf.Abs(info.Direction.x) > 0.01f ? Mathf.Sign(info.Direction.x) : -Facing;
            body.linearVelocity = new Vector2(directionX * info.KnockbackForce, knockbackLift);

            // A hit during a parry stun pushes the enemy but must not shorten the stun.
            bool keepParryStun = state == State.Stagger && parried;
            if (!keepParryStun)
            {
                EnterState(State.Stagger);
            }

            if (sprite != null && isActiveAndEnabled)
            {
                if (flashRoutine != null)
                {
                    StopCoroutine(flashRoutine);
                }
                flashRoutine = StartCoroutine(FlashRoutine());
            }
        }

        /// <summary>The player parried this enemy's attack: push it back a little and stun it for a long time.</summary>
        public void OnParried(DamageInfo attack)
        {
            if (state == State.Dead)
            {
                return;
            }

            body.linearVelocity = new Vector2(-Facing * 3f, 0f);
            EnterState(State.Stagger);
            stateTimer = parryStaggerTime;
            parried = true;
            ApplyStateColor();
        }

        private void OnDied()
        {
            state = State.Dead;

            if (flashRoutine != null)
            {
                StopCoroutine(flashRoutine);
                flashRoutine = null;
            }

            StartCoroutine(RespawnRoutine());
        }

        private IEnumerator FlashRoutine()
        {
            sprite.color = hitColor;
            yield return new WaitForSeconds(flashTime);
            ApplyStateColor();
            flashRoutine = null;
        }

        private IEnumerator RespawnRoutine()
        {
            body.linearVelocity = Vector2.zero;
            if (sprite != null)
            {
                sprite.color = hitColor;
            }

            // Short pause so the killing hit is visible, then hide the enemy.
            yield return new WaitForSeconds(0.1f);
            body.simulated = false;
            if (sprite != null)
            {
                sprite.enabled = false;
            }

            if (!respawnAfterDeath)
            {
                yield break;
            }

            yield return new WaitForSeconds(respawnDelay);

            SetCrouch(false);
            transform.position = startPosition;
            body.simulated = true;
            body.linearVelocity = Vector2.zero;
            health.ResetHealth();

            if (sprite != null)
            {
                sprite.enabled = true;
            }

            patrolDirection = 1;
            turnPauseTimer = 0f;
            jumpCooldownTimer = 0f;
            Face(1);
            EnterState(State.Patrol);
        }

        // ---------- Helpers ----------

        private bool CanSeeTarget()
        {
            if (!TargetAlive)
            {
                return false;
            }

            Vector2 delta = target.position - transform.position;
            return Mathf.Abs(delta.x) <= detectRange && Mathf.Abs(delta.y) <= sightHeight;
        }

        private bool IsGrounded()
        {
            Bounds b = bodyCollider.bounds;
            var center = new Vector2(b.center.x, b.min.y - 0.03f);
            var size = new Vector2(b.size.x * 0.9f, 0.06f);
            return Physics2D.OverlapBox(center, size, 0f, groundLayers) != null;
        }

        /// <summary>A wall that blocks even the crouched body (a low ceiling does not count).</summary>
        private bool WallAhead()
        {
            Bounds b = bodyCollider.bounds;
            float originY = canCrouch ? b.min.y + crouchHeight * 0.5f : b.center.y;
            float distance = b.extents.x + wallCheckDistance;
            return Physics2D.Raycast(new Vector2(b.center.x, originY), new Vector2(Facing, 0f), distance, groundLayers).collider != null;
        }

        private bool LedgeAhead()
        {
            Bounds b = bodyCollider.bounds;
            var origin = new Vector2(b.center.x + Facing * (b.extents.x + 0.1f), b.min.y + 0.1f);
            return Physics2D.Raycast(origin, Vector2.down, ledgeDropDistance, groundLayers).collider == null;
        }

        private void Face(int direction)
        {
            if (direction == 0 || direction == Facing)
            {
                return;
            }

            Vector3 scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x) * direction;
            transform.localScale = scale;
        }

        private void StopMoving()
        {
            SetVelocityX(0f);
        }

        private void SetVelocityX(float x)
        {
            Vector2 velocity = body.linearVelocity;
            velocity.x = x;
            body.linearVelocity = velocity;
        }

        private void ApplyStateColor()
        {
            if (sprite == null)
            {
                return;
            }

            switch (state)
            {
                case State.Windup:
                    sprite.color = windupColor;
                    break;
                case State.Strike:
                    sprite.color = strikeColor;
                    break;
                case State.Stagger:
                    sprite.color = parried ? parryColor : baseColor;
                    break;
                default:
                    sprite.color = baseColor;
                    break;
            }
        }

        private void OnDrawGizmosSelected()
        {
            // Red box: the hit area. Cyan line: how far the enemy patrols.
            Gizmos.color = Color.red;
            Vector2 center = (Vector2)transform.position + new Vector2(hitOffset.x * Facing, hitOffset.y);
            Gizmos.DrawWireCube(center, hitSize);

            Gizmos.color = Color.cyan;
            Vector3 origin = Application.isPlaying ? (Vector3)startPosition : transform.position;
            Gizmos.DrawLine(origin + Vector3.left * patrolRange, origin + Vector3.right * patrolRange);
        }
    }
}
