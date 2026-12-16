using System;
using UnityEngine;

namespace ReScriptum.Combat
{
    /// <summary>
    /// Hit points for any object. Put it on the same object as the collider that should be hit.
    /// It only keeps the numbers and announces what happened through events;
    /// what a death or a hit LOOKS like is handled by other scripts that subscribe to them.
    /// </summary>
    public class Health : MonoBehaviour, IDamageable
    {
        [Header("Health")]
        [SerializeField, Min(1)] private int maxHealth = 30;

        [Tooltip("Seconds after a hit during which further hits are ignored. 0 = none.")]
        [SerializeField, Min(0f)] private float invulnerabilityTime = 0f;

        [Header("Debug")]
        [SerializeField] private bool logDamage;

        public int Current { get; private set; }
        public int Max => maxHealth;
        public bool IsDead { get; private set; }

        /// <summary>
        /// While true, every hit is ignored. Meant to be switched on and off by one system at a time
        /// (the dodge now; slide or cutscenes later would need a counter instead of a plain switch).
        /// </summary>
        public bool IsInvulnerable { get; set; }

        /// <summary>
        /// Optional hook that can change or cancel a hit before it is applied. It receives the hit and returns
        /// the hit that should really land; returning an Amount of 0 or less cancels it completely.
        /// Used by blocking and parrying. Only one system can use it at a time.
        /// </summary>
        public Func<DamageInfo, DamageInfo> IncomingDamageFilter { get; set; }

        /// <summary>Raised after damage was applied (also for the killing hit).</summary>
        public event Action<DamageInfo> Damaged;

        /// <summary>Raised once when health reaches 0.</summary>
        public event Action Died;

        /// <summary>Raised on every change: (current, max). For health bars.</summary>
        public event Action<int, int> HealthChanged;

        private float invulnerableUntil;

        private void Awake()
        {
            Current = maxHealth;
        }

        public void TakeDamage(DamageInfo info)
        {
            if (IsDead || IsInvulnerable || Time.time < invulnerableUntil)
            {
                return;
            }

            if (IncomingDamageFilter != null)
            {
                info = IncomingDamageFilter(info);
                if (info.Amount <= 0)
                {
                    return;
                }
            }

            Current = Mathf.Max(0, Current - info.Amount);
            invulnerableUntil = Time.time + invulnerabilityTime;

            if (logDamage)
            {
                Debug.Log($"[Health] {name} took {info.Amount} damage, {Current}/{maxHealth} left");
            }

            Damaged?.Invoke(info);
            HealthChanged?.Invoke(Current, maxHealth);

            if (Current == 0)
            {
                IsDead = true;
                Died?.Invoke();
            }
        }

        /// <summary>Restores some health (never above the maximum). Does nothing to a dead object: use ResetHealth for that.</summary>
        public void Heal(int amount)
        {
            if (IsDead || amount <= 0 || Current >= maxHealth)
            {
                return;
            }

            Current = Mathf.Min(maxHealth, Current + amount);
            HealthChanged?.Invoke(Current, maxHealth);
        }

        /// <summary>
        /// Kills at once, ignoring invulnerability and damage filters. For pits and other things that must always kill.
        /// </summary>
        public void Kill()
        {
            if (IsDead)
            {
                return;
            }

            Current = 0;
            IsDead = true;
            HealthChanged?.Invoke(Current, maxHealth);
            Died?.Invoke();
        }

        /// <summary>Restores full health and brings a dead object back to life.</summary>
        public void ResetHealth()
        {
            Current = maxHealth;
            IsDead = false;
            invulnerableUntil = 0f;
            HealthChanged?.Invoke(Current, maxHealth);
        }
    }
}
