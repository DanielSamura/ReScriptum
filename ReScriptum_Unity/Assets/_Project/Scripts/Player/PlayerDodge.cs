using UnityEngine;
using ReScriptum.Combat;

namespace ReScriptum.Player
{
    /// <summary>
    /// Dodge: a quick dash in the direction Eleanor is facing. Press Shift (gamepad East) on the ground
    /// WITHOUT holding S. With S held, the same key is a slide (see PlayerCrouch).
    ///
    /// For the first part of the dash she cannot be hurt (the window is "Invulnerable Time"), and she is shown
    /// semi-transparent so the window is easy to see. After that she is still dashing, but can be hit again,
    /// so a dodge made too late does not save her. A dodge cancels an attack swing.
    ///
    /// Not here yet: dodging in the air, dodging through enemies' attacks with special effects, animation.
    /// PlayerController reads IsDodging and DodgeVelocityX to move her, and blocks jumping and turning meanwhile.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader))]
    [RequireComponent(typeof(GroundSensor))]
    [RequireComponent(typeof(Health))]
    public class PlayerDodge : MonoBehaviour
    {
        [Header("Dash")]
        [Tooltip("Total length of the dodge in seconds.")]
        [SerializeField, Min(0.05f)] private float duration = 0.25f;

        [SerializeField, Min(0f)] private float startSpeed = 11f;

        [Tooltip("Speed at the very end of the dash. The speed fades from the start speed to this one.")]
        [SerializeField, Min(0f)] private float endSpeed = 3f;

        [Header("Invulnerability")]
        [Tooltip("Seconds at the start of the dodge during which hits are ignored. Keep it shorter than the duration.")]
        [SerializeField, Min(0f)] private float invulnerableTime = 0.2f;

        [Header("Cooldown")]
        [Tooltip("Seconds after a dodge before the next one can start.")]
        [SerializeField, Min(0f)] private float cooldown = 0.5f;

        [Header("Feedback")]
        [Tooltip("Sprite that becomes see-through while she is invulnerable. If empty, the first SpriteRenderer in the children is used.")]
        [SerializeField] private SpriteRenderer sprite;

        [SerializeField, Range(0.1f, 1f)] private float invulnerableAlpha = 0.45f;

        [Header("Debug")]
        [SerializeField] private bool logDodge;

        /// <summary>True while the dash is running.</summary>
        public bool IsDodging { get; private set; }

        /// <summary>Horizontal speed the dash wants right now (signed). Only meaningful while dodging.</summary>
        public float DodgeVelocityX { get; private set; }

        private PlayerInputReader input;
        private GroundSensor groundSensor;
        private Health health;
        private PlayerCrouch crouch; // optional
        private PlayerHurt hurt;     // optional

        private float timer;
        private float cooldownTimer;
        private int direction = 1;
        private bool tinted;
        private Color originalColor = Color.white;

        private int Facing => transform.localScale.x < 0f ? -1 : 1;

        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            groundSensor = GetComponent<GroundSensor>();
            health = GetComponent<Health>();
            crouch = GetComponent<PlayerCrouch>();
            hurt = GetComponent<PlayerHurt>();

            if (sprite == null)
            {
                sprite = GetComponentInChildren<SpriteRenderer>();
            }
        }

        private void OnEnable()
        {
            input.DodgePressed += OnDodgePressed;
        }

        private void OnDisable()
        {
            input.DodgePressed -= OnDodgePressed;
            EndDodge(false);
        }

        private void OnDodgePressed()
        {
            bool allowed = !IsDodging
                           && cooldownTimer <= 0f
                           && !input.DownHeld                       // with S held the key is a slide, not a dodge
                           && groundSensor.IsGrounded
                           && (hurt == null || !hurt.IsStunned)
                           && (crouch == null || (!crouch.IsCrouching && !crouch.IsSliding));

            if (allowed)
            {
                StartDodge();
            }
        }

        private void StartDodge()
        {
            IsDodging = true;
            timer = duration;
            direction = Facing;
            DodgeVelocityX = direction * startSpeed;

            health.IsInvulnerable = invulnerableTime > 0f;
            SetTint(true);

            if (logDodge)
            {
                Debug.Log($"[Dodge] start, direction {direction}");
            }
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            cooldownTimer -= dt;

            if (!IsDodging)
            {
                return;
            }

            // A hit that lands after the invulnerable window, or running off an edge, ends the dash early.
            if ((hurt != null && hurt.IsStunned) || !groundSensor.IsGrounded)
            {
                EndDodge(true);
                return;
            }

            timer -= dt;
            float elapsed = duration - timer;
            float progress = Mathf.Clamp01(elapsed / duration);
            DodgeVelocityX = direction * Mathf.Lerp(startSpeed, endSpeed, progress);

            if (health.IsInvulnerable && elapsed >= invulnerableTime)
            {
                health.IsInvulnerable = false;
                SetTint(false);
            }

            if (timer <= 0f)
            {
                EndDodge(true);
            }
        }

        private void EndDodge(bool startCooldown)
        {
            if (!IsDodging)
            {
                return;
            }

            IsDodging = false;

            if (health != null)
            {
                health.IsInvulnerable = false;
            }
            SetTint(false);

            if (startCooldown)
            {
                cooldownTimer = cooldown;
            }

            if (logDodge)
            {
                Debug.Log("[Dodge] end");
            }
        }

        private void SetTint(bool on)
        {
            if (sprite == null || tinted == on)
            {
                return;
            }

            if (on)
            {
                originalColor = sprite.color;
                Color c = originalColor;
                c.a = invulnerableAlpha;
                sprite.color = c;
            }
            else
            {
                sprite.color = originalColor;
            }

            tinted = on;
        }
    }
}
