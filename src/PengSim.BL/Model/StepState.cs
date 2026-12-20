using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model;

/// <summary>A snapshot of the colony that every penguin sees: map, positions in ID order, occupied cells and weather.</summary>
internal readonly record struct StepState(
    IHexMap Map,
    IReadOnlyList<PenguinPosition> Positions,
    IReadOnlySet<PenguinPosition> Occupied,
    Weather Weather);
