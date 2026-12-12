using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>What a huddle penguin knows when no local cell keeps its forecast positive.</summary>
/// <param name="Map">The map of the frozen step.</param>
/// <param name="Positions">All positions of the frozen step in ID order.</param>
/// <param name="Current">The deciding penguin's cell.</param>
/// <param name="Occupied">The occupancy at the start of the step.</param>
/// <param name="Weather">The weather of the step.</param>
/// <param name="CurrentScore">The field score of the current cell.</param>
/// <param name="EdgeStep">The downwind step along the group edge, or null outside a crowd.</param>
internal readonly record struct ShelterContext(
    IHexMap Map,
    IReadOnlyList<PenguinPosition> Positions,
    PenguinPosition Current,
    IReadOnlySet<PenguinPosition> Occupied,
    Weather Weather,
    int CurrentScore,
    PenguinPosition? EdgeStep);
