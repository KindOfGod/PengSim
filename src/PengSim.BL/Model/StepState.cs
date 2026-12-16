using System.Collections.Concurrent;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model;

/// <summary>
/// What every penguin sees at one moment of a step: the map, where all penguins stand, and the weather.
/// The simulation creates one before the penguins plan their moves and one after all moves are done.
/// </summary>
/// <param name="Map">The map the penguins stand on.</param>
/// <param name="Positions">All positions in ID order, so penguin n is at index n - 1.</param>
/// <param name="Occupied">The same positions as a set, for quick "is somebody standing here?" checks.</param>
/// <param name="Weather">The weather of the step.</param>
internal readonly record struct StepState(
    IHexMap Map,
    IReadOnlyList<PenguinPosition> Positions,
    IReadOnlySet<PenguinPosition> Occupied,
    Weather Weather)
{
    /// <summary>
    /// The full field scores (<see cref="Penguins.HuddleScoring.FieldScore"/>) already computed for this snapshot,
    /// by cell. Huddle penguins share them, so each cell is rated at most once per snapshot. Safe to use from
    /// parallel planning.
    /// </summary>
    public ConcurrentDictionary<PenguinPosition, double> FieldScores { get; } = new();
}
