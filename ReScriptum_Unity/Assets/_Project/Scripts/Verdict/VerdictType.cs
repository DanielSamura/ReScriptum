namespace ReScriptum.Verdict
{
    public enum VerdictType
    {
        Execute,     // жорстоке вбивство, рахується
        Judge,       // суд, рахується
        Interrogate, // допит, лише інформація, не рахується
        Spare        // пощада, рахується окремо
        // Не змінюйте порядок значень: enum зберігається в JSON як числа. Нові додавайте лише в кінець.
    }
}
