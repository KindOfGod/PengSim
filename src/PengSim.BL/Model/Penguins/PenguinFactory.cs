using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Penguins;

/// <inheritdoc />
public sealed class PenguinFactory : IPenguinFactory
{
    /// <inheritdoc />
    public IPenguin Create(PenguinKind kind, ushort id)
    {
        return kind switch
        {
            PenguinKind.CenterApproaching => new CenterApproachingPenguin(id),
            PenguinKind.Thermal => CreateThermal(id, ThermalRuleSettings.Default),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown penguin kind.")
        };
    }

    /// <inheritdoc />
    public IPenguin CreateThermal(ushort id, ThermalRuleSettings settings)
    {
        return new ThermalPenguin(id, settings);
    }
}
