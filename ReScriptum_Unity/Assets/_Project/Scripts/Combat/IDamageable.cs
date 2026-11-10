namespace ReScriptum.Combat
{
    /// <summary>
    /// Anything that can receive a hit: the player, enemies, bosses, breakable objects.
    /// Attack code only knows this interface, so it works the same for every target.
    /// </summary>
    public interface IDamageable
    {
        void TakeDamage(DamageInfo info);
    }
}
