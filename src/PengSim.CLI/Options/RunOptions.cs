using PengSim.BL.Contracts;
using PengSim.BL.Model.Logger;

namespace PengSim.CLI.Options;

/// <summary>Everything one command-line run needs: the simulation parameters and how the run is logged.</summary>
/// <param name="Parameters">The parameters of the run, not yet validated.</param>
/// <param name="LoggingKind">The log file format, never <see cref="LoggingKind.None"/>.</param>
/// <param name="LogInterval">Every how many steps the state is logged, at least 1.</param>
internal sealed record RunOptions(ISimulationParameters Parameters, LoggingKind LoggingKind, int LogInterval);
