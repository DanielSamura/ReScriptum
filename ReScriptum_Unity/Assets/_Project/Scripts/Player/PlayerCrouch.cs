using UnityEngine;

namespace ReScriptum.Player
{
    /// <summary>
    /// Crouch and slide.
    ///  - Crouch: hold S (down) on the ground. The collider gets shorter, running is slower,
    ///    and the character stays crouched while there is something low above her head.
    ///  - Slide: press Shift (dodge) while holding S on the ground. A short burst of speed that fades out.
    ///
    /// This script only decides the state and resizes the collider and the sprite.
    /// PlayerController reads the state to change speed, block jumping and turning.
    /// The feet never move: the collider shrinks from the top.
    ///
    /// Later: Shift WITHOUT S will become the normal dodge, so slide and dodge do not fight over the key.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader))]
    [RequireComponent(typeof(CapsuleCollider2D))]
    [RequireComponent(typeof(GroundSensor))]
    public class PlayerCrouch : MonoBehaviour
    {
        private enum State
        {
            Standing,
            Crouching,
            Sliding
        }

        [Header("Crouch")]
        [Tooltip("Collider height while crouching or sliding. The standing height is read from the collider.")]
        [SerializeField, Min(0.3f)] private float crouchHeight = 1f;

        [Tooltip("Running speed multiplier while crouched (0.4 = 40% of normal speed).")]
        [SerializeField, Range(0.1f, 1f)] private float crouchSpeedMultiplier = 0.4f;

        [Header("Slide")]
        [SerializeField, Min(0f)] private float slideStartSpeed = 10f;
        [SerializeField, Min(0f)] private float slideEndSpeed = 3f;
        [SerializeField, Min(0.1f)] private float slideDuration = 0.5f;

        [Tooltip("Seconds after a slide before the next one can start.")]
        [SerializeField, Min(0f)] private float slideCooldown = 0.3f;

        [Header("Ceiling check")]
        [Tooltip("Layers that block standing up. Set this to the Ground layer.")]
        [SerializeField] private LayerMask obstacleLayers;

        [Header("Visual")]
        [Tooltip("The child object with the sprite (Visual). It is shortened together with the collider.")]
        [SerializeField] private Transform visual;

        [Header("Debug")]
        [SerializeField] private bool logStateChanges;

        public bool IsCrouching => state == State.Crouching;
        public bool IsSliding => state == State.Sliding;

        /// <summary>Running speed multiplier: below 1 while crouched, 1 otherwise.</summary>
        public float SpeedMultiplier => state == State.Crouching ? crouchSpeedMultiplier : 1f;

        /// <summary>Horizontal speed the slide wants right now (signed). Only meaningful while sliding.</summary>
        public float SlideVelocityX { get; private set; }

        /// <summary>Jumping is not allowed while crouched or sliding (Down + Jump is reserved for dropping through platforms later).</summary>
        public bool CanJump => state == State.Standing;

        private PlayerInputReader input;
        private CapsuleCollider2D body;
        private GroundSensor groundSensor;

        private State state = State.Standing;
        private float slideTimer;
        private float cooldownTimer;
        private int slideDirection = 1;

        private Vector2 standSize;
        private Vector2 standOffset;
        private Vector3 visualStandScale;
        private Vector3 visualStandPosition;

        private int Facing => transform.localScale.x < 0f ? -1 : 1;

        // Local Y of the feet. It stays the same in every state.
        private float FeetY => standOffset.y - standSize.y * 0.5f;

        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            body = GetComponent<CapsuleCollider2D>();
            groundSensor = GetComponent<GroundSensor>();

            standSize = body.size;
            standOffset = body.offset;

            if (visual != null)
            {
                visualStandScale = visual.localScale;
                visualStandPosition = visual.localPosition;
            }
        }

        private void OnEnable()
        {
            input.DodgePressed += OnDodgePressed;
        }

        private void OnDisable()
        {
            input.DodgePressed -= OnDodgePressed;
            SetState(State.Standing);
        }

        private void OnDodgePressed()
        {
            bool canSlide = state != State.Sliding
                            && cooldownTimer <= 0f
                            && input.DownHeld
                            && groundSensor.IsGrounded;

            if (!canSlide)
            {
                return;
            }

            slideDirection = Facing;
            slideTimer = slideDuration;
            SlideVelocityX = slideDirection * slideStartSpeed;
            SetState(State.Sliding);
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            cooldownTimer -= dt;

            switch (state)
            {
                case State.Standing:
                    if (input.DownHeld && groundSensor.IsGrounded)
                    {
                        SetState(State.Crouching);
                    }
                    break;

                case State.Crouching:
                    // Stand up when S is released, or when the ground disappears (walked off a ledge) - but only if there is room.
                    if ((!input.DownHeld || !groundSensor.IsGrounded) && CanStandUp())
                    {
                        SetState(State.Standing);
                    }
                    break;

                case State.Sliding:
                    slideTimer -= dt;
                    float progress = 1f - Mathf.Clamp01(slideTimer / slideDuration);
                    SlideVelocityX = slideDirection * Mathf.Lerp(slideStartSpeed, slideEndSpeed, progress);

                    if (slideTimer <= 0f || !groundSensor.IsGrounded)
                    {
                        cooldownTimer = slideCooldown;
                        bool stayLow = input.DownHeld || !CanStandUp();
                        SetState(stayLow ? State.Crouching : State.Standing);
                    }
                    break;
            }
        }

        private void SetState(State next)
        {
            if (next == state)
            {
                return;
            }

            if (logStateChanges)
            {
                Debug.Log($"[Crouch] {state} -> {next}");
            }

            state = next;
            ApplyShape(next != State.Standing);
        }

        private void ApplyShape(bool low)
        {
            if (body == null)
            {
                return;
            }

            if (low)
            {
                float lowCenterY = FeetY + crouchHeight * 0.5f;
                body.size = new Vector2(standSize.x, crouchHeight);
                body.offset = new Vector2(standOffset.x, lowCenterY);

                if (visual != null)
                {
                    float scaleFactor = crouchHeight / standSize.y;
                    visual.localScale = new Vector3(visualStandScale.x, visualStandScale.y * scaleFactor, visualStandScale.z);
                    visual.localPosition = visualStandPosition + new Vector3(0f, lowCenterY - standOffset.y, 0f);
                }
            }
            else
            {
                body.size = standSize;
                body.offset = standOffset;

                if (visual != null)
                {
                    visual.localScale = visualStandScale;
                    visual.localPosition = visualStandPosition;
                }
            }
        }

        /// <summary>Is the space between the crouched head and the standing head free?</summary>
        private bool CanStandUp()
        {
            float lowTop = FeetY + crouchHeight;
            float standTop = standOffset.y + standSize.y * 0.5f;

            // Slightly smaller than the free space so floors and walls that only touch do not count.
            float height = standTop - lowTop - 0.05f;
            if (height <= 0f)
            {
                return true;
            }

            Vector2 center = (Vector2)transform.position + new Vector2(standOffset.x * Facing, lowTop + 0.025f + height * 0.5f);
            Vector2 size = new Vector2(Mathf.Max(0.1f, standSize.x - 0.1f), height);

            return Physics2D.OverlapBox(center, size, 0f, obstacleLayers) == null;
        }
    }
}
