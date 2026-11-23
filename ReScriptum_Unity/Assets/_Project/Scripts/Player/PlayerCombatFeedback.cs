using System.Collections;
using UnityEngine;
using ReScriptum.Cameras;
using ReScriptum.Combat;

namespace ReScriptum.Player
{
    /// <summary>
    /// Makes hits feel heavy: a brief freeze (hit-stop) and a screen shake.
    ///  - When Eleanor hits something: a very short freeze and a light shake.
    ///  - When Eleanor is hit: a longer freeze and a stronger shake.
    /// It only listens to events (PlayerAttack.HitLanded and Health.Damaged), so the combat scripts
    /// do not know about it. Set any value to 0 to switch that part off.
    ///
    /// Hit-stop slows the game by changing Time.timeScale for a moment. If a pause menu changes the
    /// time scale later, the two must be made to cooperate.
    /// </summary>
    [RequireComponent(typeof(PlayerAttack))]
    [RequireComponent(typeof(Health))]
    public class PlayerCombatFeedback : MonoBehaviour
    {
        [Header("When Eleanor hits something")]
        [Tooltip("Seconds of freeze. 0.05 - 0.08 feels crisp.")]
        [SerializeField, Min(0f)] private float hitStopOnHit = 0.06f;
        [SerializeField, Min(0f)] private float shakeOnHit = 0.08f;
        [SerializeField, Min(0f)] private float shakeOnHitTime = 0.1f;

        [Header("When Eleanor is hit")]
        [SerializeField, Min(0f)] private float hitStopOnHurt = 0.1f;
        [SerializeField, Min(0f)] private float shakeOnHurt = 0.2f;
        [SerializeField, Min(0f)] private float shakeOnHurtTime = 0.2f;

        [Header("Hit-stop")]
        [Tooltip("Game speed during the freeze. 0 = full stop, 0.05 = almost stopped.")]
        [SerializeField, Range(0f, 0.5f)] private float hitStopTimeScale = 0.05f;

        [Header("References")]
        [Tooltip("The camera script that shakes. If empty, it is found in the scene.")]
        [SerializeField] private CameraFollow2D cameraFollow;

        private PlayerAttack attack;
        private Health health;
        private Coroutine hitStopRoutine;
        private float hitStopEnd;

        private void Awake()
        {
            attack = GetComponent<PlayerAttack>();
            health = GetComponent<Health>();
        }

        private void Start()
        {
            if (cameraFollow == null)
            {
                cameraFollow = FindFirstObjectByType<CameraFollow2D>();
            }

            if (cameraFollow == null)
            {
                Debug.LogWarning($"[Feedback] {name}: no CameraFollow2D found in the scene, so there will be no screen shake.", this);
            }
        }

        private void OnEnable()
        {
            attack.HitLanded += OnHitLanded;
            health.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            attack.HitLanded -= OnHitLanded;
            health.Damaged -= OnDamaged;

            // Never leave the game frozen if this object is switched off in the middle of a hit-stop.
            if (hitStopRoutine != null)
            {
                StopCoroutine(hitStopRoutine);
                hitStopRoutine = null;
                Time.timeScale = 1f;
            }
        }

        private void OnHitLanded(IDamageable target)
        {
            RequestHitStop(hitStopOnHit);
            Shake(shakeOnHit, shakeOnHitTime);
        }

        private void OnDamaged(DamageInfo info)
        {
            RequestHitStop(hitStopOnHurt);
            Shake(shakeOnHurt, shakeOnHurtTime);
        }

        private void Shake(float amplitude, float duration)
        {
            if (cameraFollow != null)
            {
                cameraFollow.Shake(amplitude, duration);
            }
        }

        /// <summary>Starts a freeze, or extends the one that is already running. Uses real time, not game time.</summary>
        private void RequestHitStop(float duration)
        {
            if (duration <= 0f)
            {
                return;
            }

            hitStopEnd = Mathf.Max(hitStopEnd, Time.unscaledTime + duration);

            if (hitStopRoutine == null)
            {
                hitStopRoutine = StartCoroutine(HitStopRoutine());
            }
        }

        private IEnumerator HitStopRoutine()
        {
            Time.timeScale = hitStopTimeScale;

            while (Time.unscaledTime < hitStopEnd)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            hitStopRoutine = null;
        }
    }
}
