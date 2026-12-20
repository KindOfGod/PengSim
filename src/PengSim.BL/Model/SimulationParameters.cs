using PengSim.BL.Contracts;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Penguins;

namespace PengSim.BL.Model;

/// <summary>Immutable simulation parameters, entered in the UI or decoded from a parameter code.</summary>
public sealed record SimulationParameters : ISimulationParameters
{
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
    public IEnvironmentFunction WindSpeed { get; init; } = new ConstantFunction(Weather.NormalHundredths);

    /// <inheritdoc />
    public IEnvironmentFunction Temperature { get; init; } = new ConstantFunction(Weather.NormalHundredths);

    /// <inheritdoc />
    /// <remarks>
    /// The side lengths are checked by creating the <see cref="HexMap"/>. Wind and cold multipliers are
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
            throw new ArgumentException("Custom hyperparameters require the final kind.", nameof(Hyperparameters));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(SimulatedSteps);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(SimulatedSteps, ISimulationParameters.MaxSimulatedSteps);

        ThrowIfOutOfRange(WindSpeed, 0, Weather.MaximumStrength, nameof(WindSpeed));
        ThrowIfOutOfRange(Temperature, 0, Weather.MaximumStrength, nameof(Temperature));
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
