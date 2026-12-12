using PengSim.BL.Contracts;
using PengSim.CLI.Arguments;

namespace PengSim.CLI.Options;

/// <summary>Reads validated simulation parameters from the command line.</summary>
internal interface IParameterOptionsReader
{
    /// <summary>
    /// Reads one option per parameter, such as <c>--side-a</c> and <c>--kind</c>. Hyperparameters given after the
    /// kind replace the kind's defaults. Without <c>--seed</c> a random seed is chosen. Throws a
    /// <see cref="CommandLineUsageException"/> for missing or unreadable options and for invalid parameters.
    /// </summary>
    ISimulationParameters Read(ICommandLineArguments arguments);

    /// <summary>
    /// Decodes a parameter code. An optional <c>--kind</c> must name the code's kind, and hyperparameters given
    /// after it replace the code's. Throws a <see cref="CommandLineUsageException"/> when the code is malformed, the
    /// kind differs, or the parameters are invalid.
    /// </summary>
    ISimulationParameters Decode(string code, ICommandLineArguments arguments);
}
