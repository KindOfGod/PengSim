using PengSim.BL.Model.Environment;

namespace PengSim.BL.Contracts;

/// <summary>Creates environment functions from a kind and its stored coefficients, for example when decoding a replay code.</summary>
public interface IEnvironmentFunctionFactory
{
    /// <summary>
    /// Creates the function of the given kind. Missing trailing coefficients are treated as zero.
    /// Throws an <see cref="ArgumentOutOfRangeException"/> for an unknown kind, too many coefficients,
    /// or coefficients the kind does not accept.
    /// </summary>
    IEnvironmentFunction Create(EnvironmentFunctionKind kind, IReadOnlyList<int> coefficients);
}
