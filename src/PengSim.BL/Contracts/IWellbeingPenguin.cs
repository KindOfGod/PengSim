using PengSim.BL.Model;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Contracts;

/// <summary>A bird that accumulates wellbeing once all moves have been resolved.</summary>
internal interface IWellbeingPenguin : IPreparedPenguin
{
    /// <summary>Credits the field at the actual destination using the colony's final positions and this step's weather.</summary>
    void Settle(IHexMap map, PenguinPosition current, IReadOnlySet<PenguinPosition> occupied, Weather weather);
}
