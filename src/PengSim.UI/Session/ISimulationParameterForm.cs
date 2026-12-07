using PengSim.BL.Contracts;
using PengSim.BL.Model.Logger;

namespace PengSim.UI.Session;

/// <summary>Collects simulation parameters from the user, one field per prompt.</summary>
internal interface ISimulationParameterForm
{
    /// <summary>
    /// Prompts for the parameters on <paramref name="screen"/> and assigns a random placement seed, then asks
    /// how the run is logged and every how many steps. Returns null when the user goes back with Escape.
    /// The parameters are not validated yet, and the logging answers are not part of them.
    /// </summary>
    (ISimulationParameters Parameters, LoggingKind LoggingKind, int LogInterval)? Read(ISessionScreen screen);
}
