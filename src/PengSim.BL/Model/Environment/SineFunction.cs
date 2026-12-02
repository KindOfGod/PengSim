using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Environment;

/// <inheritdoc />
/// <remarks>
/// <code>
/// f(step) = offset + amplitude · sin(2π · (step + shift) / period)
/// </code>
/// <list type="bullet">
/// <item><c>offset</c>: the middle value the curve oscillates around.</item>
/// <item><c>amplitude</c>: how far the curve swings above and below <c>offset</c>. The values stay within offset ± amplitude.</item>
/// <item><c>period</c>: the number of steps for one full cycle, for example 24 for a day of hourly steps.</item>
/// <item><c>shift</c>: moves the curve <c>shift</c> steps earlier. With shift 0 the curve starts at <c>offset</c> and rises;
/// with shift = period / 4 it starts at its peak.</item>
/// </list>
/// The peak is at step <c>period / 4 - shift</c> and the low at step <c>3 · period / 4 - shift</c>, repeated every period.
/// Values are stored in hundredths, so the result is scaled by <see cref="IEnvironmentFunction.ValueScale"/>.
/// Example: <c>new SineFunction(-500, 300, 24, 0)</c> is -5.00 at step 0, peaks at -2.00 at step 6,
/// is back to -5.00 at step 12, drops to -8.00 at step 18, and repeats from step 24.
/// </remarks>
public sealed record SineFunction : IEnvironmentFunction
{
    /// <summary>The shortest useful period. With a period of 1, every step hits a zero of the sine.</summary>
    private const int MinPeriodSteps = 2;

    private readonly int _offsetHundredths;
    private readonly int _amplitudeHundredths;
    private readonly int _periodSteps;
    private readonly int _shiftSteps;

    /// <inheritdoc />
    public EnvironmentFunctionKind Kind => EnvironmentFunctionKind.Sine;

    /// <inheritdoc />
    /// <remarks>Computed on each access, so record equality compares the fields, not a list reference.</remarks>
    public IReadOnlyList<int> Coefficients => [_offsetHundredths, _amplitudeHundredths, _periodSteps, _shiftSteps];

    /// <summary>Creates a curve that oscillates around an offset and repeats every <paramref name="periodSteps"/> steps.</summary>
    /// <param name="offsetHundredths">The middle value of the oscillation, in hundredths of the variable's unit.</param>
    /// <param name="amplitudeHundredths">The largest distance from the offset, in hundredths. A negative amplitude mirrors the curve, so it falls first.</param>
    /// <param name="periodSteps">The number of steps for one full cycle. At least 2, because with 1 every step hits a zero of the sine.</param>
    /// <param name="shiftSteps">
    /// How many steps earlier the curve starts, within [0, period). Larger shifts would repeat smaller ones,
    /// so each curve has exactly one code.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">The period is less than 2, or the shift is outside [0, period).</exception>
    public SineFunction(int offsetHundredths, int amplitudeHundredths, int periodSteps, int shiftSteps)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(periodSteps, MinPeriodSteps);
        ArgumentOutOfRangeException.ThrowIfNegative(shiftSteps);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(shiftSteps, periodSteps);

        _offsetHundredths = offsetHundredths;
        _amplitudeHundredths = amplitudeHundredths;
        _periodSteps = periodSteps;
        _shiftSteps = shiftSteps;
    }

    /// <inheritdoc />
    public double Evaluate(int step)
    {
        var angle = 2 * Math.PI * ((double)step + _shiftSteps) / _periodSteps;
        var hundredths = _offsetHundredths + _amplitudeHundredths * Math.Sin(angle);
        return hundredths * IEnvironmentFunction.ValueScale;
    }
}
