using UnityEngine;

namespace ReScriptum.Combat
{
    /// <summary>
    /// Everything a target needs to know about one hit.
    /// Created by whoever attacks (player, enemy, trap) and passed to IDamageable.TakeDamage.
    /// </summary>
    public readonly struct DamageInfo
    {
        /// <summary>Health points taken away.</summary>
        public readonly int Amount;

        /// <summary>Direction the hit pushes the target (from the attacker toward the target).</summary>
        public readonly Vector2 Direction;

        /// <summary>How hard the target is pushed. Used by enemies and the player later; 0 = no push.</summary>
        public readonly float KnockbackForce;

        /// <summary>Who dealt the hit. Can be used to avoid friendly fire.</summary>
        public readonly GameObject Source;

        public DamageInfo(int amount, Vector2 direction, float knockbackForce, GameObject source)
        {
            Amount = amount;
            Direction = direction;
            KnockbackForce = knockbackForce;
            Source = source;
        }
    }
}
