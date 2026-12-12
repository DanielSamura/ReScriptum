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

        /// <summary>Who dealt the hit. Can be used to avoid friendly fire and to find out who to stun after a parry.</summary>
        public readonly GameObject Source;

        /// <summary>True when the target blocked this hit. The amount and push are already reduced.</summary>
        public readonly bool Blocked;

        public DamageInfo(int amount, Vector2 direction, float knockbackForce, GameObject source, bool blocked = false)
        {
            Amount = amount;
            Direction = direction;
            KnockbackForce = knockbackForce;
            Source = source;
            Blocked = blocked;
        }

        /// <summary>A copy of this hit as it looks after a block: weaker, with a smaller push, marked as blocked.</summary>
        public DamageInfo AsBlocked(int newAmount, float newKnockbackForce)
        {
            return new DamageInfo(newAmount, Direction, newKnockbackForce, Source, true);
        }
    }
}
