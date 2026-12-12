using UnityEngine;

namespace ReScriptum.Player
{
    /// <summary>
    /// Movement of the player character: run, jump, fall.
    /// Reads input from PlayerInputReader and ground state from GroundSensor.
    /// Not here yet: dropping through thin platforms (Down + Jump), air dodge.
    ///
    /// Uses Rigidbody2D.linearVelocity (Unity 6). If the compiler says it does not exist,
    /// the project is on an older Unity version and the line must be changed.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    [RequireComponent(typeof(PlayerInputReader))]
    [RequireComponent(typeof(GroundSensor))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Horizontal movement")]
        [Tooltip("Top running speed, units per second.")]
        [SerializeField] private float maxSpeed = 7f;

        [Tooltip("How fast the character speeds up on the ground.")]
        [SerializeField] private float groundAcceleration = 70f;

        [Tooltip("How fast the character slows down on the ground when no key is held.")]
        [SerializeField] private float groundDeceleration = 90f;

        [Tooltip("Share of acceleration and deceleration kept in the air (1 = same as on the ground).")]
        [SerializeField, Range(0f, 1f)] private float airControl = 0.65f;

        [Tooltip("Horizontal input smaller than this is ignored. Above it the character runs at full speed, " +
                 "so holding W or S together with A or D does not slow the run down.")]
        [SerializeField, Range(0.05f, 0.9f)] private float horizontalDeadZone = 0.3f;

        [Tooltip("How fast the knockback speed fades out while stunned (units per second squared).")]
        [SerializeField, Min(0f)] private float stunDeceleration = 20f;

        [Header("Jump")]
        [Tooltip("Height of a full jump in units (a tall platform is out of reach if it is higher).")]
        [SerializeField] private float jumpHeight = 2.5f;

        [Tooltip("Seconds after leaving a ledge in which a jump is still allowed.")]
        [SerializeField] private float coyoteTime = 0.1f;

        [Tooltip("Seconds a jump press is remembered before landing.")]
        [SerializeField] private float jumpBufferTime = 0.1f;

        [Tooltip("Upward speed is multiplied by this when the jump button is released early (shorter jump).")]
        [SerializeField, Range(0.1f, 1f)] private float jumpCutMultiplier = 0.5f;

        [Header("Gravity")]
        [Tooltip("Gravity multiplier while rising and standing.")]
        [SerializeField] private float gravityScale = 4f;

        [Tooltip("Extra gravity multiplier while falling (heavier fall feels snappier).")]
        [SerializeField] private float fallGravityMultiplier = 1.5f;

        [Tooltip("Falling speed limit, units per second.")]
        [SerializeField] private float maxFallSpeed = 20f;

        /// <summary>True while standing on ground (not rising).</summary>
        public bool IsGrounded { get; private set; }

        /// <summary>1 = looking right, -1 = looking left. Attacks will use this direction.</summary>
        public int Facing { get; private set; } = 1;

        public Vector2 Velocity => body.linearVelocity;

        private Rigidbody2D body;
        private PlayerInputReader input;
        private GroundSensor groundSensor;
        private PlayerCrouch crouch; // optional: movement works without it
        private PlayerHurt hurt;     // optional: knockback and stun
        private PlayerDodge dodge;   // optional: dodge dash
        private PlayerBlock block;   // optional: block and parry
        private Vector3 startScale;

        private float coyoteCounter;
        private float jumpBufferCounter;
        private bool isJumping;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            input = GetComponent<PlayerInputReader>();
            groundSensor = GetComponent<GroundSensor>();
            crouch = GetComponent<PlayerCrouch>();
            hurt = GetComponent<PlayerHurt>();
            dodge = GetComponent<PlayerDodge>();
            block = GetComponent<PlayerBlock>();
            startScale = transform.localScale;

            // Physics settings are set here so fewer things must be set by hand in the Inspector.
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.gravityScale = gravityScale;

            // Zero friction: the character does not stick to walls. Speed is controlled by this script.
            var col = GetComponent<Collider2D>();
            col.sharedMaterial = new PhysicsMaterial2D("PlayerNoFriction") { friction = 0f, bounciness = 0f };
        }

        private void OnEnable()
        {
            input.JumpPressed += OnJumpPressed;
        }

        private void OnDisable()
        {
            input.JumpPressed -= OnJumpPressed;
        }

        private void OnJumpPressed()
        {
            jumpBufferCounter = jumpBufferTime;
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector2 velocity = body.linearVelocity;

            // Ground state and timers
            IsGrounded = groundSensor.IsGrounded && velocity.y <= 0.1f;

            if (IsGrounded)
            {
                coyoteCounter = coyoteTime;
            }
            else
            {
                coyoteCounter -= dt;
            }

            jumpBufferCounter -= dt;

            // Horizontal movement
            if (hurt != null && hurt.IsStunned)
            {
                // Knockback: input is ignored and the push fades out.
                velocity.x = Mathf.MoveTowards(velocity.x, 0f, stunDeceleration * dt);
            }
            else if (dodge != null && dodge.IsDodging)
            {
                // A dodge drives the speed by itself until it ends.
                velocity.x = dodge.DodgeVelocityX;
            }
            else if (crouch != null && crouch.IsSliding)
            {
                // A slide drives the speed by itself until it ends.
                velocity.x = crouch.SlideVelocityX;
            }
            else
            {
                float speedMultiplier = (crouch != null ? crouch.SpeedMultiplier : 1f)
                                        * (block != null ? block.SpeedMultiplier : 1f);
                float targetSpeed = HorizontalInput * maxSpeed * speedMultiplier;
                float rate = Mathf.Abs(targetSpeed) > 0.01f ? groundAcceleration : groundDeceleration;
                if (!IsGrounded)
                {
                    rate *= airControl;
                }
                velocity.x = Mathf.MoveTowards(velocity.x, targetSpeed, rate * dt);
            }

            // Jump: needs a remembered press AND (ground or coyote time)
            bool canJump = (crouch == null || crouch.CanJump)
                           && (hurt == null || !hurt.IsStunned)
                           && (dodge == null || !dodge.IsDodging)
                           && (block == null || !block.IsBlocking);
            if (canJump && jumpBufferCounter > 0f && coyoteCounter > 0f)
            {
                velocity.y = Mathf.Sqrt(2f * Mathf.Abs(Physics2D.gravity.y) * gravityScale * jumpHeight);
                jumpBufferCounter = 0f;
                coyoteCounter = 0f;
                isJumping = true;
            }

            // Variable jump height: releasing the button early cuts the rise short
            if (isJumping && !input.JumpHeld && velocity.y > 0f)
            {
                velocity.y *= jumpCutMultiplier;
                isJumping = false;
            }

            if (velocity.y <= 0f)
            {
                isJumping = false;
            }

            // Gravity: heavier on the way down, with a speed limit
            body.gravityScale = velocity.y < 0f ? gravityScale * fallGravityMultiplier : gravityScale;
            velocity.y = Mathf.Max(velocity.y, -maxFallSpeed);

            body.linearVelocity = velocity;

            UpdateFacing();
        }

        /// <summary>
        /// -1, 0 or 1. On a keyboard, W + D gives a diagonal vector with x of about 0.7,
        /// so the raw value would slow the run down. This turns it into a clean direction.
        /// </summary>
        private float HorizontalInput
        {
            get
            {
                float x = input.MoveX;
                if (Mathf.Abs(x) < horizontalDeadZone)
                {
                    return 0f;
                }
                return Mathf.Sign(x);
            }
        }

        private void UpdateFacing()
        {
            bool facingLocked = (crouch != null && crouch.IsSliding)
                                || (hurt != null && hurt.IsStunned)
                                || (dodge != null && dodge.IsDodging);
            if (facingLocked)
            {
                return;
            }

            float horizontal = HorizontalInput;
            if (horizontal == 0f)
            {
                return;
            }

            int direction = horizontal > 0f ? 1 : -1;
            if (direction == Facing)
            {
                return;
            }

            Facing = direction;
            transform.localScale = new Vector3(Facing * Mathf.Abs(startScale.x), startScale.y, startScale.z);
        }
    }
}
