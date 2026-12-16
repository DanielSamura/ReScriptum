using System.Collections.Generic;

namespace ReScriptum.Items
{
    public enum ItemType
    {
        Weapon,
        Consumable
    }

    /// <summary>What kind of thing an item is. The numbers and text keys live here, in one place.</summary>
    public sealed class ItemInfo
    {
        public string Id;
        public string NameKey;
        public string DescriptionKey;
        public ItemType Type;

        /// <summary>How many fit in one slot. Weapons are 1: you either have one or you do not.</summary>
        public int MaxStack = 1;

        /// <summary>For healing items: health restored on use.</summary>
        public int HealAmount;
    }

    /// <summary>
    /// Every item that exists in the game right now. To add an item: add a line here and the texts in Localization.cs.
    ///
    /// Weapon ids are the same as the weapon's Name Key in PlayerWeapons, so the inventory and the weapon
    /// system find each other by that id. The weapon names are placeholders (test weapons).
    ///
    /// There is deliberately no mana potion: the game has no mana yet, and an item that does nothing
    /// would be a decorative item. It can be added together with a mana system.
    /// </summary>
    public static class ItemCatalog
    {
        public const string Sword = "weapon.sword";
        public const string Spear = "weapon.spear";
        public const string Dagger = "weapon.dagger";
        public const string HealingPotion = "potion.heal";

        private static readonly Dictionary<string, ItemInfo> items = new Dictionary<string, ItemInfo>
        {
            { Sword, new ItemInfo { Id = Sword, NameKey = "weapon.sword", DescriptionKey = "desc.weapon.sword", Type = ItemType.Weapon } },
            { Spear, new ItemInfo { Id = Spear, NameKey = "weapon.spear", DescriptionKey = "desc.weapon.spear", Type = ItemType.Weapon } },
            { Dagger, new ItemInfo { Id = Dagger, NameKey = "weapon.dagger", DescriptionKey = "desc.weapon.dagger", Type = ItemType.Weapon } },
            {
                HealingPotion,
                new ItemInfo
                {
                    Id = HealingPotion, NameKey = "item.potion.heal", DescriptionKey = "desc.potion.heal",
                    Type = ItemType.Consumable, MaxStack = 9, HealAmount = 40
                }
            }
        };

        public static bool TryGet(string id, out ItemInfo info)
        {
            if (id == null)
            {
                info = null;
                return false;
            }

            return items.TryGetValue(id, out info);
        }
    }
}
