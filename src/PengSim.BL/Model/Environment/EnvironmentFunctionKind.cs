namespace PengSim.BL.Model.Environment;

/// <summary>The function shapes available for environment variables. The values are part of the replay-code format.</summary>
public enum EnvironmentFunctionKind : byte
{
    /// <summary>A fixed value. Coefficients: value.</summary>
    Constant = 0,

    /// <summary>A steady trend. Coefficients: start value, change, steps over which the change happens.</summary>
    Linear = 1,

    /// <summary>An oscillation. Coefficients: offset, amplitude, period in steps, shift in steps.</summary>
    Sine = 2,

    /// <summary>A sudden switch. Coefficients: value before, value after, step at which the switch happens.</summary>
    Step = 3,
}
