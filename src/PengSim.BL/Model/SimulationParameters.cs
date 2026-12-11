using PengSim.BL.Contracts;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Penguins;

namespace PengSim.BL.Model;

/// <summary>Immutable simulation parameters, entered in the UI or decoded from a parameter code.</summary>
public sealed record SimulationParameters : ISimulationParameters
{
    /// <summary>The lowest accepted temperature. The coldest temperature ever measured is -89.2 °C, in Antarctica.</summary>
    private const double MinTemperatureCelsius = -90;

    /// <summary>The highest accepted temperature.</summary>
    private const double MaxTemperatureCelsius = 60;

    /// <summary>The lowest accepted wind speed. Negative speeds are rejected rather than clamped.</summary>
    private const double MinWindSpeedMetersPerSecond = 0;

    /// <summary>The highest accepted wind speed, 432 km/h, above the strongest Antarctic katabatic winds.</summary>
    private const double MaxWindSpeedMetersPerSecond = 120;

    /// <inheritdoc />
    public required ushort SideA { get; init; }

    /// <inheritdoc />
    public required ushort SideB { get; init; }

    /// <inheritdoc />
    public required ushort SideC { get; init; }

    /// <inheritdoc />
    public required ushort PenguinPopulation { get; init; }

    /// <inheritdoc />
    public required PenguinDistribution PenguinDistribution { get; init; }

    /// <inheritdoc />
    public required PenguinKind PenguinKind { get; init; }

    /// <inheritdoc />
    public HuddleSettings Huddle { get; init; } = HuddleSettings.Default;

    /// <inheritdoc />
    public ushort Seed { get; init; }

    /// <inheritdoc />
    public required int SimulatedSteps { get; init; }

    /// <inheritdoc />
    public required IEnvironmentFunction WindDirection { get; init; }

    /// <inheritdoc />
    public required IEnvironmentFunction WindSpeed { get; init; }

    /// <inheritdoc />
    public required IEnvironmentFunction Temperature { get; init; }

    /// <inheritdoc />
    /// <remarks>
    /// The side lengths are checked by creating the <see cref="HexMap"/>. Wind speed and temperature are
    /// evaluated at every step, so any function kind is checked by the values it actually produces.
    /// Wind direction has no range because it is wrapped into [0, 360).
    /// </remarks>
    public void Validate()
    {
        IHexMap mapWithValidSides = new HexMap(SideA, SideB, SideC);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(PenguinPopulation);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((long)PenguinPopulation, mapWithValidSides.CellCount, nameof(PenguinPopulation));
        if (!Enum.IsDefined(PenguinDistribution))
        {
            throw new ArgumentOutOfRangeException(
                nameof(PenguinDistribution), PenguinDistribution, "Unknown distribution.");
        }

        if (PenguinDistribution == PenguinDistribution.CenteredUniform &&
            PenguinPopulation > CenteredUniformDistribution.CreateRegion(mapWithValidSides).CellCount)
        {
            throw new ArgumentOutOfRangeException(nameof(PenguinPopulation), "The population must fit in the central hexagon.");
        }

        if (!Enum.IsDefined(PenguinKind))
        {
            throw new ArgumentOutOfRangeException(nameof(PenguinKind), PenguinKind, "Unknown penguin kind.");
        }

        ArgumentOutOfRangeException.ThrowIfZero(Huddle.SightRange);
        ArgumentOutOfRangeException.ThrowIfZero(Huddle.ForecastSteps);
        if (PenguinKind == PenguinKind.LegacyHuddle && Huddle.ForecastSteps != HuddleSettings.Default.ForecastSteps)
        {
            throw new ArgumentException("Legacy codes only support X, Y and Z.", nameof(Huddle));
        }
        if (PenguinKind is not (PenguinKind.MinimalHuddle or PenguinKind.PersistentHuddle or PenguinKind.DirectHuddle or PenguinKind.ReevaluatingHuddle or PenguinKind.DensityHuddle or PenguinKind.ShelterHuddle or PenguinKind.LeewardHuddle or PenguinKind.WindFollowingHuddle or PenguinKind.DenseEdgeHuddle or PenguinKind.LegacyHuddle) && Huddle != HuddleSettings.Default)
        {
            throw new ArgumentException("Custom huddle settings require the MinimalHuddle kind.", nameof(Huddle));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(SimulatedSteps);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(SimulatedSteps, ISimulationParameters.MaxSimulatedSteps);

        ThrowIfOutOfRange(WindSpeed, MinWindSpeedMetersPerSecond, MaxWindSpeedMetersPerSecond, nameof(WindSpeed));
        ThrowIfOutOfRange(Temperature, MinTemperatureCelsius, MaxTemperatureCelsius, nameof(Temperature));
    }

    /// <summary>
    /// Throws an <see cref="ArgumentOutOfRangeException"/> when the function leaves [min, max]
    /// at any step from 0 to <see cref="SimulatedSteps"/>.
    /// </summary>
    private void ThrowIfOutOfRange(IEnvironmentFunction function, double min, double max, string name)
    {
        for (var step = 0; step <= SimulatedSteps; step++)
        {
            var value = function.Evaluate(step);
            if (value < min || value > max)
            {
                throw new ArgumentOutOfRangeException(
                    name, value, $"At step {step}, the value must be between {min} and {max}.");
            }
        }
    }
}
