using UnityEngine;
using ReScriptum.Core;

namespace ReScriptum.Cameras
{
    /// <summary>
    /// Side-view camera for the 2D game. Put it on the Main Camera.
    ///  - Follows the target smoothly (horizontal and vertical smoothing are separate).
    ///  - Looks a little ahead in the direction the target faces, so the player sees more of what is coming.
    ///  - Has a vertical dead zone: small jumps do not make the whole screen bob up and down.
    ///  - Optional limits keep the camera inside the level.
    ///  - Shake(amplitude, duration) adds a short screen shake for hits. It keeps running during hit-stop.
    ///
    /// This is a small own script instead of the Cinemachine package, to keep the project simple for now.
    /// It can be replaced by Cinemachine later if the camera needs more (zones, blends, cutscenes).
    /// The namespace is "Cameras" (plural) on purpose: a namespace called "Camera" would hide UnityEngine.Camera.
    /// </summary>
    public class CameraFollow2D : MonoBehaviour
    {
        [Header("Target")]
        [Tooltip("What the camera follows. If empty, the object with the Player tag is used.")]
        [SerializeField] private Transform target;

        [Header("Framing")]
        [Tooltip("Shifts the view centre relative to the target. A positive Y shows a bit more of the space above her.")]
        [SerializeField] private Vector2 offset = new Vector2(0f, 1f);

        [Tooltip("How far ahead of the target the camera looks, in the direction she faces.")]
        [SerializeField, Min(0f)] private float lookAheadDistance = 1.5f;

        [Tooltip("How slowly the look-ahead changes when she turns around.")]
        [SerializeField, Min(0.01f)] private float lookAheadSmoothTime = 0.35f;

        [Header("Smoothing")]
        [Tooltip("Smaller = the camera sticks to the target more tightly horizontally.")]
        [SerializeField, Min(0.01f)] private float smoothTimeX = 0.12f;

        [Tooltip("Smaller = the camera follows vertical movement more tightly.")]
        [SerializeField, Min(0.01f)] private float smoothTimeY = 0.3f;

        [Tooltip("The camera follows vertically only when the target is farther than this from the view centre.")]
        [SerializeField, Min(0f)] private float verticalDeadZone = 0.8f;

        [Header("Limits (optional)")]
        [Tooltip("Keep the camera centre inside the box below. Switch on once the level has real edges.")]
        [SerializeField] private bool useLimits;
        [SerializeField] private Vector2 minPosition = new Vector2(-20f, -10f);
        [SerializeField] private Vector2 maxPosition = new Vector2(20f, 10f);

        private Vector2 focus;
        private float velocityX;
        private float velocityY;
        private float lookAhead;
        private float lookAheadVelocity;
        private float fixedZ;

        private float shakeAmplitude;
        private float shakeDuration = 1f;
        private float shakeTime;

        private void Awake()
        {
            fixedZ = transform.position.z;
        }

        private void Start()
        {
            if (target == null)
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null)
                {
                    target = player.transform;
                }
                else
                {
                    Debug.LogWarning($"[Camera] {name}: no Target set and no object with the Player tag found.", this);
                }
            }

            SnapToTarget();
        }

        /// <summary>Puts the camera on the target at once, without smoothing. Useful after a teleport.</summary>
        public void SnapToTarget()
        {
            if (target == null)
            {
                return;
            }

            focus = (Vector2)target.position + offset;
            velocityX = 0f;
            velocityY = 0f;
            lookAhead = 0f;
            lookAheadVelocity = 0f;
            transform.position = new Vector3(focus.x, focus.y, fixedZ);
        }

        /// <summary>
        /// Short screen shake. A stronger shake replaces a weaker one that is still running;
        /// a weaker one never cuts a strong one short.
        /// </summary>
        public void Shake(float amplitude, float duration)
        {
            // The player's Screen shake setting scales (or switches off) every shake.
            amplitude *= GameSettings.ScreenShakeScale;

            if (amplitude <= 0f || duration <= 0f)
            {
                return;
            }

            float remaining = shakeTime > 0f ? shakeAmplitude * (shakeTime / shakeDuration) : 0f;
            if (amplitude < remaining)
            {
                return;
            }

            shakeAmplitude = amplitude;
            shakeDuration = duration;
            shakeTime = duration;
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            // Look ahead the way the target faces (the target flips its X scale when it turns).
            float facing = target.localScale.x < 0f ? -1f : 1f;
            lookAhead = Mathf.SmoothDamp(lookAhead, facing * lookAheadDistance, ref lookAheadVelocity, lookAheadSmoothTime);

            Vector2 desired = (Vector2)target.position + offset + new Vector2(lookAhead, 0f);

            // Vertical dead zone: follow only the part of the movement that leaves the zone.
            float deltaY = desired.y - focus.y;
            float desiredY = focus.y;
            if (Mathf.Abs(deltaY) > verticalDeadZone)
            {
                desiredY = desired.y - Mathf.Sign(deltaY) * verticalDeadZone;
            }

            focus.x = Mathf.SmoothDamp(focus.x, desired.x, ref velocityX, smoothTimeX);
            focus.y = Mathf.SmoothDamp(focus.y, desiredY, ref velocityY, smoothTimeY);

            Vector2 position = focus;
            if (useLimits)
            {
                position.x = Mathf.Clamp(position.x, minPosition.x, maxPosition.x);
                position.y = Mathf.Clamp(position.y, minPosition.y, maxPosition.y);
            }

            // Shake is added on top and uses real time, so it keeps going while the game is frozen by hit-stop.
            Vector2 shake = Vector2.zero;
            if (shakeTime > 0f)
            {
                shakeTime -= Time.unscaledDeltaTime;
                float strength = Mathf.Max(0f, shakeTime) / shakeDuration;
                shake = Random.insideUnitCircle * (shakeAmplitude * strength);
            }

            transform.position = new Vector3(position.x + shake.x, position.y + shake.y, fixedZ);
        }

        private void OnDrawGizmosSelected()
        {
            if (!useLimits)
            {
                return;
            }

            // Yellow box: the area the camera CENTRE may move in.
            Gizmos.color = Color.yellow;
            Vector2 center = (minPosition + maxPosition) * 0.5f;
            Vector2 size = maxPosition - minPosition;
            Gizmos.DrawWireCube(center, size);
        }
    }
}
