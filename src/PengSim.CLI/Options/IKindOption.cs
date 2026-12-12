using PengSim.CLI.Arguments;

namespace PengSim.CLI.Options;

/// <summary>Reads <c>--kind &lt;name|n&gt;[,neighbor_weight[,wind_weight[,sight_range[,forecast_steps]]]]</c>.</summary>
internal interface IKindOption
{
    /// <summary>
    /// Returns the kind and its hyperparameter overrides, or null when <c>--kind</c> was not given. Throws a
    /// <see cref="CommandLineUsageException"/> for an unknown kind, an unreadable value, or more values than the
    /// kind has hyperparameters.
    /// </summary>
    KindSelection? Read(ICommandLineArguments arguments);
}
