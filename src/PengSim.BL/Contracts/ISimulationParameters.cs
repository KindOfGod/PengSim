using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Penguins;

namespace PengSim.BL.Contracts;

/// <summary>Describes everything needed to create and run one simulation.</summary>
/// <remarks>
/// The map is a hexagon whose opposite sides have equal length, so three side
/// lengths describe it fully. See <see cref="IHexMap"/> for its coordinates.
/// </remarks>
public interface ISimulationParameters
{
    /// <summary>
    /// The largest accepted <see cref="SimulatedSteps"/>. It keeps <see cref="Validate"/>, which evaluates the
    /// environment functions at every step, fast and finite, and lies far above the planned 180,000 steps.
    /// </summary>
    const int MaxSimulatedSteps = 5_000_000;

    /// <summary>Gets the number of cells along the top and bottom sides.</summary>
    ushort SideA { get; }

    /// <summary>Gets the number of cells along the upper-right and lower-left sides.</summary>
    ushort SideB { get; }

    /// <summary>Gets the number of cells along the upper-left and lower-right sides.</summary>
    ushort SideC { get; }

    /// <summary>Gets the number of penguins placed before the first iteration. At least 1 and at most the map's cell count.</summary>
    ushort PenguinPopulation { get; }

    /// <summary>Gets how penguins are spread across the map before the first iteration.</summary>
    PenguinDistribution PenguinDistribution { get; }

    /// <summary>Gets the number of outer cell rings excluded from initial thermal placement. Zero uses the whole map.</summary>
    ushort InitialMargin { get; }

    /// <summary>
    /// Gets the movement behavior and logged state of every penguin in the run.
    /// <see cref="Validate"/> rejects values that are not defined in <see cref="Model.Penguins.PenguinKind"/>.
    /// </summary>
    PenguinKind PenguinKind { get; }

    /// <summary>Gets the local planning and search parameters of thermal penguins.</summary>
    ThermalRuleSettings ThermalRules { get; }

    /// <summary>Gets the seed for every random draw in a run, such as the initial placement and the move order in each step. The same seed gives the same run.</summary>
    ushort Seed { get; }

    /// <summary>
    /// Gets the number of steps to calculate after the initial placement.
    /// <see cref="Validate"/> rejects values outside [1, <see cref="MaxSimulatedSteps"/>].
    /// </summary>
    int SimulatedSteps { get; }

    /// <summary>
    /// Gets the direction the wind blows from over the steps, in degrees.
    /// Values outside [0, 360) are wrapped into that range when evaluated.
    /// </summary>
    IEnvironmentFunction WindDirection { get; }

    /// <summary>
    /// Gets the wind speed over the steps, in meters per second.
    /// <see cref="Validate"/> rejects values outside [0, 120] at any step.
    /// </summary>
    IEnvironmentFunction WindSpeed { get; }

    /// <summary>
    /// Gets the air temperature over the steps, in degrees Celsius.
    /// <see cref="Validate"/> rejects values outside [-90, 60] at any step.
    /// </summary>
    IEnvironmentFunction Temperature { get; }

    /// <summary>
    /// Throws an <see cref="ArgumentException"/> if the parameters cannot describe a
    /// valid simulation, for example when the map is too large or the population does not fit.
    /// </summary>
    void Validate();
}
