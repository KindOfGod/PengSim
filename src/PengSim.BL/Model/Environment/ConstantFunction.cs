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
public sealed class ConstantFunction : IEnvironmentFunction
{
    private readonly int _valueHundredths;

    /// <inheritdoc />
    public EnvironmentFunctionKind Kind => EnvironmentFunctionKind.Constant;

    /// <inheritdoc />
    public IReadOnlyList<int> Coefficients { get; }

    /// <summary>Creates a function that has the same value at every step.</summary>
    /// <param name="valueHundredths">The value in hundredths of the variable's unit, for example -2000 for -20.00 °C.</param>
    public ConstantFunction(int valueHundredths)
    {
        _valueHundredths = valueHundredths;
        Coefficients = [valueHundredths];
    }

    /// <inheritdoc />
    public double Evaluate(int step)
    {
        return _valueHundredths * IEnvironmentFunction.ValueScale;
    }
}
