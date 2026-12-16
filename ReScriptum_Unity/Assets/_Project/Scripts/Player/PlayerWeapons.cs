using System;
using UnityEngine;
using ReScriptum.Core;
using ReScriptum.Items;

namespace ReScriptum.Player
{
    /// <summary>
    /// A small set of weapons for testing. A weapon is simply a different combo for PlayerAttack:
    /// number of hits, damage, speed, reach and hit area. Switch with Tab (gamepad: right shoulder).
    /// The current weapon is shown in the corner of the screen (a temporary test display).
    ///
    /// Everything is editable in the Inspector (the Weapons list), so new weapons need no code.
    /// The names ("Sword", "Spear", "Dagger") are PLACEHOLDERS for testing combat feel. They are not
    /// final items of the story. Real weapons will be decided together with the lore and the art.
    ///
    /// Not here yet: picking up weapons, an inventory, per-weapon sprites. For now the list is fixed.
    /// Switching is not possible in the middle of a swing, while stunned, or while the game is paused.
    /// </summary>
    [RequireComponent(typeof(PlayerAttack))]
    [RequireComponent(typeof(PlayerInputReader))]
    public class PlayerWeapons : MonoBehaviour
    {
        [Serializable]
        public class Weapon
        {
            [Tooltip("Key in Localization.cs that gives the weapon's name, for example weapon.sword.")]
            public string nameKey = "weapon.sword";

            [Tooltip("Colour of the debug hit-area box while this weapon is swinging.")]
            public Color attackColor = new Color(1f, 0.25f, 0.25f, 0.5f);

            [Tooltip("The hits of the combo, in order. The last one is the finisher.")]
            public PlayerAttack.ComboStep[] comboSteps;
        }

        [Header("Weapons")]
        [Tooltip("The first one is equipped at the start. Tab goes to the next one.")]
        [SerializeField] private Weapon[] weapons = CreateDefaultWeapons();

        [Header("Debug")]
        [Tooltip("Show the current weapon in the top-left corner of the Game view.")]
        [SerializeField] private bool showWeaponLabel = true;

        public Weapon Current => weapons != null && weapons.Length > 0 ? weapons[currentIndex] : null;

        /// <summary>Raised after another weapon was equipped.</summary>
        public event Action<Weapon> WeaponChanged;

        private PlayerAttack attack;
        private PlayerInputReader input;
        private PlayerHurt hurt;
        private PlayerInventory inventory; // optional: if present, only owned weapons can be equipped
        private int currentIndex;

        private void Awake()
        {
            attack = GetComponent<PlayerAttack>();
            input = GetComponent<PlayerInputReader>();
            hurt = GetComponent<PlayerHurt>();
            inventory = GetComponent<PlayerInventory>();
        }

        private void Start()
        {
            // Start with the first weapon the player actually owns.
            for (int i = 0; i < weapons.Length; i++)
            {
                if (IsOwned(weapons[i]))
                {
                    Equip(i);
                    return;
                }
            }

            Equip(0);
        }

        private void OnEnable()
        {
            input.SwitchWeaponPressed += OnSwitchPressed;
        }

        private void OnDisable()
        {
            input.SwitchWeaponPressed -= OnSwitchPressed;
        }

        private void OnSwitchPressed()
        {
            if (weapons == null || weapons.Length < 2)
            {
                return;
            }

            bool busy = attack.IsAttacking
                        || GameState.IsPaused
                        || (hurt != null && hurt.IsStunned);
            if (busy)
            {
                return;
            }

            // Go to the next weapon the player owns.
            for (int step = 1; step < weapons.Length; step++)
            {
                int index = (currentIndex + step) % weapons.Length;
                if (IsOwned(weapons[index]))
                {
                    Equip(index);
                    return;
                }
            }
        }

        /// <summary>Equips the weapon with this key (used by the inventory screen). Returns false if there is no such weapon or it is not owned.</summary>
        public bool EquipByKey(string nameKey)
        {
            if (weapons == null)
            {
                return false;
            }

            for (int i = 0; i < weapons.Length; i++)
            {
                if (weapons[i].nameKey == nameKey && IsOwned(weapons[i]))
                {
                    Equip(i);
                    return true;
                }
            }

            return false;
        }

        public bool IsEquipped(string nameKey)
        {
            return Current != null && Current.nameKey == nameKey;
        }

        private bool IsOwned(Weapon weapon)
        {
            return inventory == null || inventory.Has(weapon.nameKey);
        }

        private void Equip(int index)
        {
            if (weapons == null || weapons.Length == 0)
            {
                return;
            }

            currentIndex = Mathf.Clamp(index, 0, weapons.Length - 1);
            Weapon weapon = weapons[currentIndex];

            attack.SetCombo(weapon.comboSteps, weapon.attackColor);
            WeaponChanged?.Invoke(weapon);
        }

        private void OnGUI()
        {
            if (!showWeaponLabel || Current == null)
            {
                return;
            }

            string text = Localization.Get("weapon.label") + ": " + Localization.Get(Current.nameKey)
                          + "  [Tab]  (" + (currentIndex + 1) + "/" + weapons.Length + ")";
            GUI.Label(new Rect(10f, 150f, 500f, 24f), text);
        }

        // ---------- Default test weapons ----------

        private static Weapon[] CreateDefaultWeapons()
        {
            return new[]
            {
                // Balanced: three quick hits and a heavy finisher.
                new Weapon
                {
                    nameKey = "weapon.sword",
                    attackColor = new Color(1f, 0.25f, 0.25f, 0.5f),
                    comboSteps = new[]
                    {
                        new PlayerAttack.ComboStep
                        {
                            name = "Slash 1", damage = 8, knockbackForce = 4f,
                            windupTime = 0.06f, activeTime = 0.08f, recoveryTime = 0.16f,
                            hitOffset = new Vector2(0.9f, 0f), hitSize = new Vector2(1.1f, 1.2f)
                        },
                        new PlayerAttack.ComboStep
                        {
                            name = "Slash 2", damage = 10, knockbackForce = 5f,
                            windupTime = 0.06f, activeTime = 0.08f, recoveryTime = 0.18f,
                            hitOffset = new Vector2(0.95f, 0.05f), hitSize = new Vector2(1.2f, 1.2f)
                        },
                        new PlayerAttack.ComboStep
                        {
                            name = "Finisher", damage = 16, knockbackForce = 10f,
                            windupTime = 0.12f, activeTime = 0.12f, recoveryTime = 0.4f,
                            hitOffset = new Vector2(1.1f, 0f), hitSize = new Vector2(1.5f, 1.3f)
                        }
                    }
                },

                // Long and narrow: hits from far away, but slower, and only two hits.
                new Weapon
                {
                    nameKey = "weapon.spear",
                    attackColor = new Color(0.3f, 0.75f, 1f, 0.5f),
                    comboSteps = new[]
                    {
                        new PlayerAttack.ComboStep
                        {
                            name = "Thrust", damage = 11, knockbackForce = 5f,
                            windupTime = 0.12f, activeTime = 0.09f, recoveryTime = 0.26f,
                            hitOffset = new Vector2(1.5f, 0.05f), hitSize = new Vector2(2.3f, 0.45f)
                        },
                        new PlayerAttack.ComboStep
                        {
                            name = "Heavy thrust", damage = 18, knockbackForce = 9f,
                            windupTime = 0.18f, activeTime = 0.12f, recoveryTime = 0.45f,
                            hitOffset = new Vector2(1.6f, 0f), hitSize = new Vector2(2.6f, 0.7f)
                        }
                    }
                },

                // Short and very fast: four hits with little damage and a small area.
                new Weapon
                {
                    nameKey = "weapon.dagger",
                    attackColor = new Color(0.7f, 1f, 0.4f, 0.5f),
                    comboSteps = new[]
                    {
                        new PlayerAttack.ComboStep
                        {
                            name = "Stab 1", damage = 4, knockbackForce = 2f,
                            windupTime = 0.03f, activeTime = 0.06f, recoveryTime = 0.10f,
                            hitOffset = new Vector2(0.7f, 0f), hitSize = new Vector2(0.8f, 1f)
                        },
                        new PlayerAttack.ComboStep
                        {
                            name = "Stab 2", damage = 4, knockbackForce = 2f,
                            windupTime = 0.03f, activeTime = 0.06f, recoveryTime = 0.10f,
                            hitOffset = new Vector2(0.7f, 0f), hitSize = new Vector2(0.8f, 1f)
                        },
                        new PlayerAttack.ComboStep
                        {
                            name = "Stab 3", damage = 5, knockbackForce = 3f,
                            windupTime = 0.03f, activeTime = 0.06f, recoveryTime = 0.12f,
                            hitOffset = new Vector2(0.75f, 0f), hitSize = new Vector2(0.9f, 1f)
                        },
                        new PlayerAttack.ComboStep
                        {
                            name = "Flurry end", damage = 9, knockbackForce = 6f,
                            windupTime = 0.05f, activeTime = 0.08f, recoveryTime = 0.30f,
                            hitOffset = new Vector2(0.85f, 0f), hitSize = new Vector2(1f, 1.1f)
                        }
                    }
                }
            };
        }
    }
}
