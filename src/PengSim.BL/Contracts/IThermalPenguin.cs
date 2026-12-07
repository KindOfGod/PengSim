using PengSim.BL.Model;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Penguins;

namespace PengSim.BL.Contracts;

/// <summary>A penguin that evaluates its local heat balance before moving and settles its body once per minute.</summary>
public interface IThermalPenguin : IPenguin
{
    /// <summary>Whether the energy reserve is depleted after the latest settlement.</summary>
    bool IsExhausted { get; }

    /// <summary>Measures initial exposure once placement is complete, without charging a minute or advancing behavior.</summary>
    void InitializeSite(IHexMap map, PenguinPosition current, IReadOnlySet<PenguinPosition> occupied, Weather weather);

    /// <summary>Chooses one free adjacent cell or the current cell, using live occupancy and the run's seeded generator.</summary>
    PenguinPosition ChooseMove(IHexMap map, PenguinPosition current, IReadOnlySet<PenguinPosition> occupied,
        Weather weather, ThermalRuleSettings settings, Random random);

    /// <summary>Charges the executed move once, in the final occupancy after all penguins have moved.</summary>
    void Settle(IHexMap map, PenguinPosition previous, PenguinPosition destination,
        IReadOnlySet<PenguinPosition> occupied, Weather weather);
}
