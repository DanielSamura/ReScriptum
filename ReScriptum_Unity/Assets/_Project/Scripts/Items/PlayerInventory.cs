using System;
using System.Collections.Generic;
using UnityEngine;
using ReScriptum.Combat;
using ReScriptum.Core;
using ReScriptum.Player;

namespace ReScriptum.Items
{
    /// <summary>What happened when the player tried to use an item.</summary>
    public enum UseResult
    {
        Used,
        NotUsable,
        HealthFull,
        Dead,
        TooSoon
    }

    /// <summary>
    /// What Eleanor carries: the weapons she owns and the potions she has.
    /// This script only keeps the list and uses potions. Showing the list is done by InventoryMenu,
    /// and equipping weapons by PlayerWeapons, which asks this script which weapons she owns.
    ///
    /// Quick use: press H (gamepad d-pad up) to drink a healing potion without opening the inventory.
    /// A potion is not used when health is already full, so it is never wasted.
    ///
    /// Not here yet: dropping items, selling, saving. Items are added with Add (for example by ItemPickup).
    /// </summary>
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(PlayerInputReader))]
    public class PlayerInventory : MonoBehaviour
    {
        [Serializable]
        public class Slot
        {
            [Tooltip("Item id from ItemCatalog, for example weapon.sword or potion.heal.")]
            public string itemId;

            [Min(1)] public int count = 1;
        }

        [Header("Starting items")]
        [SerializeField] private List<Slot> startingItems = new List<Slot>
        {
            new Slot { itemId = ItemCatalog.Sword, count = 1 },
            new Slot { itemId = ItemCatalog.Spear, count = 1 },
            new Slot { itemId = ItemCatalog.Dagger, count = 1 },
            new Slot { itemId = ItemCatalog.HealingPotion, count = 3 }
        };

        [Header("Potions")]
        [Tooltip("Seconds between two potions, so they cannot be drunk in a blink.")]
        [SerializeField, Min(0f)] private float potionCooldown = 0.8f;

        [Header("Debug")]
        [Tooltip("Show the potion counter in the top-left corner of the Game view.")]
        [SerializeField] private bool showPotionLabel = true;

        [SerializeField] private bool logItems = true;

        private readonly List<Slot> slots = new List<Slot>();
        private Health health;
        private PlayerInputReader input;
        private float nextPotionTime;

        public IReadOnlyList<Slot> Slots => slots;

        /// <summary>Raised whenever the contents change (items added, removed or used).</summary>
        public event Action Changed;

        /// <summary>Raised after an item was used successfully.</summary>
        public event Action<ItemInfo> ItemUsed;

        private void Awake()
        {
            health = GetComponent<Health>();
            input = GetComponent<PlayerInputReader>();

            foreach (Slot start in startingItems)
            {
                Add(start.itemId, start.count);
            }
        }

        private void OnEnable()
        {
            input.UsePotionPressed += OnUsePotionPressed;
        }

        private void OnDisable()
        {
            input.UsePotionPressed -= OnUsePotionPressed;
        }

        // ---------- Contents ----------

        public int Count(string itemId)
        {
            Slot slot = Find(itemId);
            return slot != null ? slot.count : 0;
        }

        public bool Has(string itemId)
        {
            return Count(itemId) > 0;
        }

        /// <summary>Adds items. Returns how many were really added (less than asked if the stack is full, 0 for an unknown item).</summary>
        public int Add(string itemId, int amount)
        {
            if (amount <= 0 || !ItemCatalog.TryGet(itemId, out ItemInfo info))
            {
                return 0;
            }

            Slot slot = Find(itemId);
            if (slot == null)
            {
                slot = new Slot { itemId = itemId, count = 0 };
                slots.Add(slot);
            }

            int free = info.MaxStack - slot.count;
            int added = Mathf.Clamp(amount, 0, Mathf.Max(0, free));
            slot.count += added;

            if (slot.count <= 0)
            {
                slots.Remove(slot);
            }

            if (added > 0)
            {
                Changed?.Invoke();
            }

            return added;
        }

        /// <summary>Takes items away. Returns false (and takes nothing) if there are not enough.</summary>
        public bool Remove(string itemId, int amount)
        {
            Slot slot = Find(itemId);
            if (slot == null || amount <= 0 || slot.count < amount)
            {
                return false;
            }

            slot.count -= amount;
            if (slot.count == 0)
            {
                slots.Remove(slot);
            }

            Changed?.Invoke();
            return true;
        }

        // ---------- Using items ----------

        /// <summary>Uses a consumable (a healing potion). Weapons are not "used": they are equipped through PlayerWeapons.</summary>
        public UseResult TryUse(string itemId)
        {
            if (!ItemCatalog.TryGet(itemId, out ItemInfo info) || info.Type != ItemType.Consumable || !Has(itemId))
            {
                return UseResult.NotUsable;
            }

            if (health.IsDead)
            {
                return UseResult.Dead;
            }

            if (info.HealAmount > 0)
            {
                if (health.Current >= health.Max)
                {
                    return UseResult.HealthFull;
                }

                // Unscaled time, so the cooldown also runs while the inventory menu has the game paused.
                if (Time.unscaledTime < nextPotionTime)
                {
                    return UseResult.TooSoon;
                }

                nextPotionTime = Time.unscaledTime + potionCooldown;
                health.Heal(info.HealAmount);
            }

            Remove(itemId, 1);

            if (logItems)
            {
                Debug.Log($"[Inventory] used {itemId}, health {health.Current}/{health.Max}, {Count(itemId)} left");
            }

            ItemUsed?.Invoke(info);
            return UseResult.Used;
        }

        private void OnUsePotionPressed()
        {
            TryUse(ItemCatalog.HealingPotion);
        }

        private Slot Find(string itemId)
        {
            foreach (Slot slot in slots)
            {
                if (slot.itemId == itemId)
                {
                    return slot;
                }
            }
            return null;
        }

        private void OnGUI()
        {
            if (!showPotionLabel)
            {
                return;
            }

            string text = Localization.Get("inventory.potions") + ": " + Count(ItemCatalog.HealingPotion) + "  [H]";
            GUI.Label(new Rect(10f, 175f, 400f, 24f), text);
        }
    }
}
