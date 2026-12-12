namespace ReScriptum.Combat
{
    /// <summary>
    /// Something whose attack can be parried. When the player parries a hit, the attacker (found through
    /// DamageInfo.Source) is told with OnParried and decides how to react, for example by being stunned.
    /// </summary>
    public interface IParryable
    {
        void OnParried(DamageInfo attack);
    }
}
