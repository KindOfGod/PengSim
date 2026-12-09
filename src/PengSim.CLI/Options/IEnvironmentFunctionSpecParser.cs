using PengSim.BL.Contracts;
using PengSim.CLI.Arguments;

namespace PengSim.CLI.Options;

/// <summary>Reads an environment function written as <c>kind:coefficient,coefficient,...</c>.</summary>
internal interface IEnvironmentFunctionSpecParser
{
    /// <summary>
    /// Parses <paramref name="spec"/>, such as <c>constant:-20</c> or <c>sine:-10,5,1000,0</c>, into a function.
    /// Value coefficients are decimals in the variable's unit; step coefficients are whole numbers.
    /// Throws a <see cref="CommandLineUsageException"/> naming <paramref name="optionName"/> when the spec cannot be
    /// read or the function rejects its coefficients.
    /// </summary>
    IEnvironmentFunction Parse(string optionName, string spec);
}
