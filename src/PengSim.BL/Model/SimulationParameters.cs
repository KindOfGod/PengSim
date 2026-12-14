using PengSim.BL.Contracts;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Penguins;

namespace PengSim.BL.Model;

/// <summary>Immutable simulation parameters, entered in the UI or decoded from a parameter code.</summary>
public sealed record SimulationParameters : ISimulationParameters
{
    /// <summary>The normal wind speed in the hundredths of m/s that a constant function stores.</summary>
    private const int NormalWindSpeedHundredths = 1950;

    /// <summary>The normal temperature in the hundredths of °C that a constant function stores.</summary>
    private const int NormalTemperatureHundredths = -2330;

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
    public HuddleHyperparameters Hyperparameters { get; init; } = HuddleHyperparameters.Default;

    /// <inheritdoc />
    public ushort Seed { get; init; }

    /// <inheritdoc />
    public required int SimulatedSteps { get; init; }

    /// <inheritdoc />
    public required IEnvironmentFunction WindDirection { get; init; }

    /// <inheritdoc />
    public IEnvironmentFunction WindSpeed { get; init; } = new ConstantFunction(NormalWindSpeedHundredths);

    /// <inheritdoc />
    public IEnvironmentFunction Temperature { get; init; } = new ConstantFunction(NormalTemperatureHundredths);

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

        ArgumentOutOfRangeException.ThrowIfZero(Hyperparameters.SightRange);
        ArgumentOutOfRangeException.ThrowIfZero(Hyperparameters.ForecastSteps);
        if (!PenguinKind.UsesHyperparameters() && Hyperparameters != HuddleHyperparameters.Default)
        {
            throw new ArgumentException("Custom hyperparameters require a huddle kind.", nameof(Hyperparameters));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(SimulatedSteps);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(SimulatedSteps, ISimulationParameters.MaxSimulatedSteps);

        ThrowIfOutOfRange(WindSpeed, Weather.MinWindSpeedMetersPerSecond, Weather.MaxWindSpeedMetersPerSecond, nameof(WindSpeed));
        ThrowIfOutOfRange(Temperature, Weather.MinTemperatureCelsius, Weather.MaxTemperatureCelsius, nameof(Temperature));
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
            if (!double.IsFinite(value) || value < min || value > max)
            {
                throw new ArgumentOutOfRangeException(
                    name, value, $"At step {step}, the value must be between {min} and {max}.");
            }
        }
    }
}
