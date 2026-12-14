using PengSim.BL.Model.Environment;

namespace PengSim.BL.Contracts;

/// <summary>
/// A deterministic environment value over simulation steps, such as wind speed or temperature,
/// described by a kind and the integer coefficients stored in the replay code.
/// </summary>
public interface IEnvironmentFunction
{
    /// <summary>
    /// Converts a stored value coefficient to the variable's unit. Value coefficients are stored in hundredths,
    /// so user input is rounded to two decimal places. This precision is part of the replay-code format.
    /// </summary>
    const double ValueScale = 0.01;

    /// <summary>Gets the shape of this function, which defines how <see cref="Coefficients"/> are read.</summary>
    EnvironmentFunctionKind Kind { get; }

    /// <summary>
    /// Gets the coefficients exactly as they are stored in the replay code, in the order the kind defines.
    /// Value coefficients are in units of <see cref="ValueScale"/>; step coefficients are in whole steps.
    /// </summary>
    IReadOnlyList<int> Coefficients { get; }

    /// <summary>
    /// Returns the raw value at the given step, in the variable's unit, before the variable applies
    /// its own clamping or wrapping. The same step always returns the same value.
    /// </summary>
    double Evaluate(int step);
}
