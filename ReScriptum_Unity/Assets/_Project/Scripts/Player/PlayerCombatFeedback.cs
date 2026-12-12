using System.Collections;
using UnityEngine;
using ReScriptum.Cameras;
using ReScriptum.Combat;
using ReScriptum.Core;

namespace ReScriptum.Player
{
    /// <summary>
    /// Makes hits feel heavy: a brief freeze (hit-stop) and a screen shake.
    ///  - When Eleanor hits something: a very short freeze and a light shake (stronger for the combo finisher).
    ///  - When Eleanor is hit: a longer freeze and a stronger shake.
    ///  - When she parries: a clear, sharp freeze and shake, so the moment feels earned.
    /// It only listens to events (PlayerAttack.HitLanded, Health.Damaged, PlayerBlock.Parried), so the combat scripts
    /// do not know about it. Set any value to 0 to switch that part off.
    ///
    /// Hit-stop slows the game by changing Time.timeScale for a moment. It cooperates with the pause menu
    /// through GameState, so a freeze never un-pauses the game. The Hit-stop option in the settings switches it off.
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

        [Header("When the combo finisher lands")]
        [SerializeField, Min(0f)] private float hitStopOnFinisher = 0.1f;
        [SerializeField, Min(0f)] private float shakeOnFinisher = 0.18f;
        [SerializeField, Min(0f)] private float shakeOnFinisherTime = 0.15f;

        [Header("When Eleanor is hit")]
        [SerializeField, Min(0f)] private float hitStopOnHurt = 0.1f;
        [SerializeField, Min(0f)] private float shakeOnHurt = 0.2f;
        [SerializeField, Min(0f)] private float shakeOnHurtTime = 0.2f;

        [Header("When Eleanor parries")]
        [SerializeField, Min(0f)] private float hitStopOnParry = 0.14f;
        [SerializeField, Min(0f)] private float shakeOnParry = 0.15f;
        [SerializeField, Min(0f)] private float shakeOnParryTime = 0.15f;

        [Header("Hit-stop")]
        [Tooltip("Game speed during the freeze. 0 = full stop, 0.05 = almost stopped.")]
        [SerializeField, Range(0f, 0.5f)] private float hitStopTimeScale = 0.05f;

        [Header("References")]
        [Tooltip("The camera script that shakes. If empty, it is found in the scene.")]
        [SerializeField] private CameraFollow2D cameraFollow;

        private PlayerAttack attack;
        private Health health;
        private PlayerBlock block; // optional
        private Coroutine hitStopRoutine;
        private float hitStopEnd;

        private void Awake()
        {
            attack = GetComponent<PlayerAttack>();
            health = GetComponent<Health>();
            block = GetComponent<PlayerBlock>();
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

            if (block != null)
            {
                block.Parried += OnParried;
            }
        }

        private void OnDisable()
        {
            attack.HitLanded -= OnHitLanded;
            health.Damaged -= OnDamaged;

            if (block != null)
            {
                block.Parried -= OnParried;
            }

            // Never leave the game frozen if this object is switched off in the middle of a hit-stop.
            if (hitStopRoutine != null)
            {
                StopCoroutine(hitStopRoutine);
                hitStopRoutine = null;
                Time.timeScale = GameState.IsPaused ? 0f : 1f;
            }
        }

        private void OnHitLanded(IDamageable target)
        {
            if (attack.LastHitWasFinisher)
            {
                RequestHitStop(hitStopOnFinisher);
                Shake(shakeOnFinisher, shakeOnFinisherTime);
            }
            else
            {
                RequestHitStop(hitStopOnHit);
                Shake(shakeOnHit, shakeOnHitTime);
            }
        }

        private void OnDamaged(DamageInfo info)
        {
            RequestHitStop(hitStopOnHurt);
            Shake(shakeOnHurt, shakeOnHurtTime);
        }

        private void OnParried()
        {
            RequestHitStop(hitStopOnParry);
            Shake(shakeOnParry, shakeOnParryTime);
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
            if (duration <= 0f || !GameSettings.HitStopEnabled || GameState.IsPaused)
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

            // If the game was paused during the freeze, it must stay paused.
            Time.timeScale = GameState.IsPaused ? 0f : 1f;
            hitStopRoutine = null;
        }
    }
}
