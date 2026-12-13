using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Environment;

/// <inheritdoc />
/// <remarks>
/// Wind direction is wrapped into [0, 360). Wind and cold factors are rounded to hundredths for scoring and logging.
/// </remarks>
/// <param name="windDirection">The wind direction in degrees, any value.</param>
/// <param name="windSpeed">The validated wind multiplier.</param>
/// <param name="temperature">The validated cold multiplier.</param>
public sealed class WeatherProvider(
    IEnvironmentFunction windDirection,
    IEnvironmentFunction windSpeed,
    IEnvironmentFunction temperature) : IWeatherProvider
{
    /// <summary>The angle of one full turn, in degrees.</summary>
    private const double FullTurnDegrees = 360;

    /// <inheritdoc />
    public Weather GetWeather(int step)
    {
        return new Weather(
            WrapToFullTurn(windDirection.Evaluate(step)),
            windSpeed.Evaluate(step),
            temperature.Evaluate(step));
    }

    /// <summary>Wraps an angle into [0, 360), so -90 becomes 270 and 450 becomes 90.</summary>
    private static double WrapToFullTurn(double degrees)
    {
        var remainder = degrees % FullTurnDegrees;
        if (remainder < 0)
        {
            remainder += FullTurnDegrees;
        }

        // A tiny negative angle such as -1e-15 rounds up to a full turn when 360 is added.
        return remainder == FullTurnDegrees ? 0 : remainder;
    }
}
