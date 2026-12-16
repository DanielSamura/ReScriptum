using UnityEngine;

namespace ReScriptum.Items
{
    /// <summary>
    /// An item lying in the world. Eleanor picks it up by walking into it.
    /// Put it on an object with a Collider 2D that has Is Trigger switched on.
    ///
    /// If the inventory cannot take the item (it already has that weapon, or the potion stack is full),
    /// the pickup stays where it is, so nothing is lost.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class ItemPickup : MonoBehaviour
    {
        [Tooltip("Item id from ItemCatalog: weapon.sword, weapon.spear, weapon.dagger or potion.heal.")]
        [SerializeField] private string itemId = ItemCatalog.HealingPotion;

        [SerializeField, Min(1)] private int amount = 1;

        [Tooltip("Remove the object from the scene after it was picked up.")]
        [SerializeField] private bool destroyOnPickup = true;

        private void Reset()
        {
            // Make a newly added pickup work at once: the collider must be a trigger.
            var col = GetComponent<Collider2D>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            PlayerInventory inventory = other.GetComponentInParent<PlayerInventory>();
            if (inventory == null)
            {
                return;
            }

            int added = inventory.Add(itemId, amount);
            if (added <= 0)
            {
                return;
            }

            if (destroyOnPickup)
            {
                Destroy(gameObject);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }
    }
}
