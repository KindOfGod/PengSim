namespace PengSim.BL.Model.Penguins;

/// <summary>Behavioral experiment settings for thermoregulating penguins. Time is measured in one-minute steps.</summary>
public sealed record ThermalRuleSettings(int Horizon = 1, int SearchRadius = 30, int StagnationSteps = 5, int RandomSteps = 1)
{
    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Horizon);
        ArgumentOutOfRangeException.ThrowIfNegative(SearchRadius);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(StagnationSteps);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(RandomSteps);
    }
}
