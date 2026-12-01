using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Environment;

/// <inheritdoc />
/// <remarks>
/// <code>
/// f(step) = before   if step &lt; switchStep
///           after    otherwise
/// </code>
/// <list type="bullet">
/// <item><c>before</c>: the value for steps 0 to <c>switchStep - 1</c>.</item>
/// <item><c>after</c>: the value from <c>switchStep</c> on.</item>
/// <item><c>switchStep</c>: the first step that uses <c>after</c>. With 0 the function is always <c>after</c>;
/// beyond the last simulated step it is always <c>before</c>.</item>
/// </list>
/// Values are stored in hundredths, so the result is scaled by <see cref="IEnvironmentFunction.ValueScale"/>.
/// Example: <c>new StepFunction(500, 2500, 300)</c> is 5.00 for steps 0 to 299 and 25.00 from step 300 on.
/// </remarks>
public sealed record StepFunction : IEnvironmentFunction
{
    private readonly int _beforeHundredths;
    private readonly int _afterHundredths;
    private readonly int _switchStep;

    /// <inheritdoc />
    public EnvironmentFunctionKind Kind => EnvironmentFunctionKind.Step;

    /// <inheritdoc />
    /// <remarks>Computed on each access, so record equality compares the fields, not a list reference.</remarks>
    public IReadOnlyList<int> Coefficients => [_beforeHundredths, _afterHundredths, _switchStep];

    /// <summary>Creates a function that jumps from one value to another at <paramref name="switchStep"/>.</summary>
    /// <param name="beforeHundredths">The value before the switch, in hundredths of the variable's unit.</param>
    /// <param name="afterHundredths">The value from the switch on, in hundredths.</param>
    /// <param name="switchStep">The first step that uses <paramref name="afterHundredths"/>. At least 0.</param>
    /// <exception cref="ArgumentOutOfRangeException">The switch step is negative.</exception>
    public StepFunction(int beforeHundredths, int afterHundredths, int switchStep)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(switchStep);

        _beforeHundredths = beforeHundredths;
        _afterHundredths = afterHundredths;
        _switchStep = switchStep;
    }

    /// <inheritdoc />
    public double Evaluate(int step)
    {
        var hundredths = step < _switchStep ? _beforeHundredths : _afterHundredths;
        return hundredths * IEnvironmentFunction.ValueScale;
    }
}
