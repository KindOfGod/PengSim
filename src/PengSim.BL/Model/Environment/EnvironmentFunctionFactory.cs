using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Environment;

/// <inheritdoc />
public sealed class EnvironmentFunctionFactory : IEnvironmentFunctionFactory
{
    /// <inheritdoc />
    public IEnvironmentFunction Create(EnvironmentFunctionKind kind, IReadOnlyList<int> coefficients)
    {
        var padded = PadWithZeros(coefficients, CoefficientCount(kind));
        return kind switch
        {
            EnvironmentFunctionKind.Constant => new ConstantFunction(padded[0]),
            EnvironmentFunctionKind.Linear => new LinearFunction(padded[0], padded[1], padded[2]),
            EnvironmentFunctionKind.Sine => new SineFunction(padded[0], padded[1], padded[2], padded[3]),
            EnvironmentFunctionKind.Step => new StepFunction(padded[0], padded[1], padded[2]),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown environment function kind."),
        };
    }

    /// <summary>Returns how many coefficients the given kind stores.</summary>
    private static int CoefficientCount(EnvironmentFunctionKind kind)
    {
        return kind switch
        {
            EnvironmentFunctionKind.Constant => 1,
            EnvironmentFunctionKind.Linear => 3,
            EnvironmentFunctionKind.Sine => 4,
            EnvironmentFunctionKind.Step => 3,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown environment function kind."),
        };
    }

    /// <summary>
    /// Fills missing trailing coefficients with zero, because the replay code omits them.
    /// Throws an <see cref="ArgumentOutOfRangeException"/> when there are more coefficients than expected.
    /// </summary>
    private static int[] PadWithZeros(IReadOnlyList<int> coefficients, int expectedCount)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(coefficients.Count, expectedCount, nameof(coefficients));

        var padded = new int[expectedCount];
        for (var i = 0; i < coefficients.Count; i++)
        {
            padded[i] = coefficients[i];
        }

        return padded;
    }
}
