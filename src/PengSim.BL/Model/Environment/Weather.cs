namespace PengSim.BL.Model.Environment;

/// <summary>
/// The evaluated weather of one step, with the per-variable rules already applied.
/// It is computed once per step and passed to every penguin, and it is never stored in the history.
/// </summary>
/// <param name="WindDirectionDegrees">The direction the wind blows from, in degrees within [0, 360).</param>
/// <param name="WindSpeedMetersPerSecond">The wind speed in meters per second, within the validated range.</param>
/// <param name="TemperatureCelsius">The air temperature in degrees Celsius, within the validated range.</param>
public readonly record struct Weather(
    double WindDirectionDegrees,
    double WindSpeedMetersPerSecond,
    double TemperatureCelsius);
