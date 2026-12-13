using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Environment;

/// <inheritdoc />
/// <remarks>
/// <code>
/// f(step) = value
/// </code>
/// Returns the same value at every step. The coefficient is stored in hundredths, so the result is
/// <c>value · <see cref="IEnvironmentFunction.ValueScale"/></c>.
/// Example: <c>new ConstantFunction(-2000)</c> is -20.00 at every step.
/// </remarks>
public sealed record ConstantFunction : IEnvironmentFunction
{
    private readonly int _valueHundredths;

    /// <inheritdoc />
    public EnvironmentFunctionKind Kind => EnvironmentFunctionKind.Constant;

    /// <inheritdoc />
    /// <remarks>Computed on each access, so record equality compares the fields, not a list reference.</remarks>
    public IReadOnlyList<int> Coefficients => [_valueHundredths];

    /// <summary>Creates a function that has the same value at every step.</summary>
    /// <param name="valueHundredths">The value in hundredths of the variable's unit, for example 100 for a multiplier of 1.00.</param>
    public ConstantFunction(int valueHundredths)
    {
        _valueHundredths = valueHundredths;
    }

    /// <inheritdoc />
    public double Evaluate(int step)
    {
        return _valueHundredths * IEnvironmentFunction.ValueScale;
    }
}
