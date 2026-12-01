using PengSim.BL.Model.Environment;

namespace PengSim.BL.Contracts;

/// <summary>Evaluates the environment functions of one run for a given step.</summary>
public interface IWeatherProvider
{
    /// <summary>
    /// Returns the weather at the given step. The move that produces frame <paramref name="step"/>
    /// uses this weather, so frame 0 (the initial placement) shows the weather at step 0.
    /// The same step always returns the same weather, so callers can recompute it instead of storing it.
    /// </summary>
    Weather GetWeather(int step);
}
