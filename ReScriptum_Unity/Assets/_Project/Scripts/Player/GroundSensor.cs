using UnityEngine;

namespace ReScriptum.Player
{
    /// <summary>
    /// Answers one question: is there ground right under the character's feet?
    /// It checks a small box just below the feet against the chosen "ground" layers.
    /// It does not move anything. PlayerController (and later enemies) read IsGrounded.
    /// Select the object in the Scene view to see the box (green = ground, red = air).
    /// </summary>
    public class GroundSensor : MonoBehaviour
    {
        [Tooltip("Layers that count as ground. Must NOT be 'Nothing', otherwise the character is never grounded.")]
        [SerializeField] private LayerMask groundLayers;

        [Tooltip("Size of the check box in world units. Make it a bit narrower than the collider.")]
        [SerializeField] private Vector2 boxSize = new Vector2(0.7f, 0.1f);

        [Tooltip("Position of the box centre relative to this object. Y = minus half of the collider height.")]
        [SerializeField] private Vector2 boxOffset = new Vector2(0f, -0.9f);

        public bool IsGrounded => Physics2D.OverlapBox(Center, boxSize, 0f, groundLayers) != null;

        private Vector2 Center => (Vector2)transform.position + boxOffset;

        private void OnDrawGizmosSelected()
        {
            if (Application.isPlaying)
            {
                Gizmos.color = IsGrounded ? Color.green : Color.red;
            }
            else
            {
                Gizmos.color = Color.yellow;
            }

            Gizmos.DrawWireCube(Center, boxSize);
        }
    }
}
