namespace PengSim.BL.Model.Penguins;

/// <summary>Controls how wind speed at a bird's position depends on upwind neighbors.</summary>
public enum ThermalWindLaw
{
    Direct = 0,
    Linear = 1,
    Quadratic = 2,
}

/// <summary>Selects the exponent on the fraction of occupied neighboring fields in the huddle heat term.</summary>
public enum ThermalHeatLaw
{
    Linear = 0,
    Quadratic = 1,
}

/// <summary>Settings for the sequential thermal movement rules used in FF1.</summary>
/// <param name="Order">Priority of sight (S), exploration (Z) and local thermal choice (E).</param>
/// <param name="Wind">How upwind neighbors reduce wind exposure.</param>
/// <param name="Heat">How neighboring birds contribute to the huddle heat term.</param>
public sealed record ThermalRuleSettings(string Order, ThermalWindLaw Wind, ThermalHeatLaw Heat)
{
    /// <summary>Uses exploration, then sight, then local thermal choice, with direct shelter and linear heating.</summary>
    public static ThermalRuleSettings Default { get; } = new("ZSE", ThermalWindLaw.Direct, ThermalHeatLaw.Linear);

    /// <summary>All selectable permutations of the three decision rules.</summary>
    public static IReadOnlyList<string> Orders { get; } = ["ZSE", "ZES", "SZE", "SEZ", "EZS", "ESZ"];

    /// <summary>Checks that all three rules occur once and both laws are recognized.</summary>
    public void Validate()
    {
        if (!Orders.Contains(Order))
        {
            throw new ArgumentException("The rule order must contain S, Z and E exactly once.", nameof(Order));
        }

        if (!Enum.IsDefined(Wind))
        {
            throw new ArgumentOutOfRangeException(nameof(Wind), Wind, "Unknown thermal wind law.");
        }

        if (!Enum.IsDefined(Heat))
        {
            throw new ArgumentOutOfRangeException(nameof(Heat), Heat, "Unknown huddle heat law.");
        }
    }
}
