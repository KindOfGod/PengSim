using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Environment;

/// <inheritdoc />
/// <remarks>
/// <code>
/// f(step) = start + change · step / duration
/// </code>
/// <list type="bullet">
/// <item><c>start</c>: the value at step 0.</item>
/// <item><c>change</c>: how much the value rises (positive) or falls (negative) within <c>duration</c> steps.</item>
/// <item><c>duration</c>: the number of steps over which <c>change</c> happens. Together with <c>change</c> it sets the slope.</item>
/// </list>
/// The trend continues past <c>duration</c>; it is not capped. The slope is given as a change over a duration,
/// because an integer slope per step would be too coarse for long runs. Values are stored in hundredths, so the
/// result is scaled by <see cref="IEnvironmentFunction.ValueScale"/>.
/// Example: <c>new LinearFunction(-1000, 300, 500)</c> is -10.00 at step 0, -7.00 at step 500, and -4.00 at step 1000.
/// </remarks>
public sealed record LinearFunction : IEnvironmentFunction
{
    private readonly int _startHundredths;
    private readonly int _changeHundredths;
    private readonly int _durationSteps;

    /// <inheritdoc />
    public EnvironmentFunctionKind Kind => EnvironmentFunctionKind.Linear;

    /// <inheritdoc />
    /// <remarks>Computed on each access, so record equality compares the fields, not a list reference.</remarks>
    public IReadOnlyList<int> Coefficients => [_startHundredths, _changeHundredths, _durationSteps];

    /// <summary>Creates a steady trend that starts at a value and changes by a fixed amount every <paramref name="durationSteps"/> steps.</summary>
    /// <param name="startHundredths">The value at step 0, in hundredths of the variable's unit.</param>
    /// <param name="changeHundredths">The change within <paramref name="durationSteps"/> steps, in hundredths. Negative values make the trend fall.</param>
    /// <param name="durationSteps">The number of steps over which <paramref name="changeHundredths"/> happens. At least 1.</param>
    /// <exception cref="ArgumentOutOfRangeException">The duration is less than 1.</exception>
    public LinearFunction(int startHundredths, int changeHundredths, int durationSteps)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(durationSteps);

        _startHundredths = startHundredths;
        _changeHundredths = changeHundredths;
        _durationSteps = durationSteps;
    }

    /// <inheritdoc />
    public double Evaluate(int step)
    {
        var hundredths = _startHundredths + (double)_changeHundredths * step / _durationSteps;
        return hundredths * IEnvironmentFunction.ValueScale;
    }
}
