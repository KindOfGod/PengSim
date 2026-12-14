namespace PengSim.BL.Model.Environment;

/// <summary>
/// The evaluated weather of one step, in real units, with the exposure factors derived for scoring.
/// It is computed once per step and passed to every penguin, and it is never stored in the history.
/// </summary>
/// <remarks>
/// Scoring uses whole hundredths of two factors, where 1 means normal weather. Wind strength scales with the speed,
/// so 0 m/s is calm and <see cref="NormalWindSpeedMetersPerSecond"/> is 1. Cold strength scales with the degrees
/// below <see cref="NoColdTemperatureCelsius"/>, the lower end of the penguins' comfort zone, so
/// <see cref="NormalTemperatureCelsius"/> is 1 and comfortable or warmer air is 0. The need for shelter is the cold
/// strength capped at 1: wind only chills a bird as far as it needs shelter, so it has no effect in comfortable air.
/// </remarks>
public readonly record struct Weather
{
    /// <summary>The hundredths of a factor that represent normal weather.</summary>
    public const int NormalHundredths = 100;

    /// <summary>The wind speed that gives a wind strength of 1.</summary>
    public const double NormalWindSpeedMetersPerSecond = 19.5;

    /// <summary>The air temperature that gives a cold strength of 1.</summary>
    public const double NormalTemperatureCelsius = -23.3;

    /// <summary>The lower end of the comfort zone (-10 to 20 °C): at and above it cold has no effect.</summary>
    public const double NoColdTemperatureCelsius = -10;

    /// <summary>The lowest accepted wind speed. Negative speeds are rejected rather than clamped.</summary>
    public const double MinWindSpeedMetersPerSecond = 0;

    /// <summary>The highest accepted wind speed, 432 km/h, above the strongest Antarctic katabatic winds.</summary>
    public const double MaxWindSpeedMetersPerSecond = 120;

    /// <summary>The lowest accepted temperature. The coldest temperature ever measured is -89.2 °C, in Antarctica.</summary>
    public const double MinTemperatureCelsius = -90;

    /// <summary>The highest accepted temperature.</summary>
    public const double MaxTemperatureCelsius = 60;

    /// <summary>Gets the direction the wind blows from, in degrees within [0, 360).</summary>
    public double WindDirectionDegrees { get; }

    /// <summary>Gets the wind speed in meters per second.</summary>
    public double WindSpeedMetersPerSecond { get; }

    /// <summary>Gets the air temperature in degrees Celsius.</summary>
    public double TemperatureCelsius { get; }

    /// <summary>Gets the wind strength in whole hundredths, where 0 is calm and 100 is normal.</summary>
    internal int WindHundredths { get; }

    /// <summary>Gets the cold strength in whole hundredths, where 0 is no cold and 100 is normal.</summary>
    internal int ColdHundredths { get; }

    /// <summary>
    /// Gets how much a bird needs shelter, in whole hundredths: the cold strength capped at 100, so 0 in comfortable
    /// air and 100 at normal cold or colder.
    /// </summary>
    internal int ShelterNeedHundredths => Math.Min(ColdHundredths, NormalHundredths);

    /// <summary>Gets the wind strength scaled by the need for shelter, in whole hundredths. It is 0 in comfortable air.</summary>
    internal int FeltWindHundredths { get; }

    /// <summary>Gets the wind exposure multiplier that scoring uses. Zero disables wind effects.</summary>
    public double WindStrength => (double)WindHundredths / NormalHundredths;

    /// <summary>Gets the cold exposure multiplier that scoring uses. Larger values mean colder conditions.</summary>
    public double ColdStrength => (double)ColdHundredths / NormalHundredths;

    /// <summary>Gets the upwind hex direction, numbered counterclockwise from east.
    /// The wind-from bearings of E, NE, NW, W, SW and SE are 90, 30, 330, 270, 210 and 150 degrees.</summary>
    public int UpwindDirection => (7 - (int)Math.Floor(WindDirectionDegrees / 60) % 6) % 6;

    /// <summary>Creates the weather of one step from real measurements within the accepted ranges.</summary>
    /// <param name="windDirectionDegrees">The direction the wind blows from, in degrees within [0, 360).</param>
    /// <param name="windSpeedMetersPerSecond">The wind speed in meters per second.</param>
    /// <param name="temperatureCelsius">The air temperature in degrees Celsius.</param>
    public Weather(double windDirectionDegrees, double windSpeedMetersPerSecond, double temperatureCelsius)
    {
        ThrowIfOutOfRange(windSpeedMetersPerSecond, MinWindSpeedMetersPerSecond, MaxWindSpeedMetersPerSecond,
            nameof(windSpeedMetersPerSecond));
        ThrowIfOutOfRange(temperatureCelsius, MinTemperatureCelsius, MaxTemperatureCelsius, nameof(temperatureCelsius));

        WindDirectionDegrees = windDirectionDegrees;
        WindSpeedMetersPerSecond = windSpeedMetersPerSecond;
        TemperatureCelsius = temperatureCelsius;
        WindHundredths = ToHundredths(windSpeedMetersPerSecond / NormalWindSpeedMetersPerSecond);
        var degreesBelowNoCold = Math.Max(0, NoColdTemperatureCelsius - temperatureCelsius);
        ColdHundredths = ToHundredths(degreesBelowNoCold / (NoColdTemperatureCelsius - NormalTemperatureCelsius));
        FeltWindHundredths = ToHundredths((double)WindHundredths * ShelterNeedHundredths / (NormalHundredths * NormalHundredths));
    }

    private static void ThrowIfOutOfRange(double value, double min, double max, string name)
    {
        if (!double.IsFinite(value) || value < min || value > max)
        {
            throw new ArgumentOutOfRangeException(name, value, $"Expected a value between {min} and {max}.");
        }
    }

    private static int ToHundredths(double strength)
    {
        return (int)Math.Round(strength * NormalHundredths, MidpointRounding.AwayFromZero);
    }
}
