using PengSim.BL.Model.Environment;

namespace PengSim.Web.Model;

/// <summary>Names each coefficient of an environment function kind and says whether it is a value or a step count.</summary>
internal static class EnvironmentCoefficients
{
    /// <summary>The coefficients of each kind, in the order the codec stores them.</summary>
    public static IReadOnlyDictionary<EnvironmentFunctionKind, IReadOnlyList<CoefficientInfo>> ByKind { get; } =
        new Dictionary<EnvironmentFunctionKind, IReadOnlyList<CoefficientInfo>>
        {
            [EnvironmentFunctionKind.Constant] = [new("value", true)],
            [EnvironmentFunctionKind.Linear] = [new("start", true), new("change", true), new("over steps", false)],
            [EnvironmentFunctionKind.Sine] =
                [new("middle", true), new("swing", true), new("period steps", false), new("shift steps", false)],
            [EnvironmentFunctionKind.Step] = [new("before", true), new("after", true), new("switch at step", false)],
        };
}

/// <summary>One coefficient of an environment function kind.</summary>
/// <param name="Label">A short label for the page.</param>
/// <param name="IsValue">True for a value in the variable's unit, false for a whole number of steps.</param>
internal sealed record CoefficientInfo(string Label, bool IsValue);
