namespace PengSim.BL.Model.Environment;

/// <summary>
/// The evaluated weather of one step, with the per-variable rules already applied.
/// It is computed once per step and passed to every penguin, and it is never stored in the history.
/// </summary>
public readonly record struct Weather
{
    public const int NormalHundredths = 100;
    public const int MaximumStrength = 2;

    public double WindDirectionDegrees { get; }
    internal int WindHundredths { get; }
    internal int ColdHundredths { get; }

    /// <summary>Wind exposure multiplier. Zero disables wind effects.</summary>
    public double WindStrength => (double)WindHundredths / NormalHundredths;

    /// <summary>Cold exposure multiplier. Larger values mean colder conditions.</summary>
    public double ColdStrength => (double)ColdHundredths / NormalHundredths;

    /// <summary>Gets the upwind hex direction, numbered counterclockwise from east.
    /// The wind-from bearings of E, NE, NW, W, SW and SE are 90, 30, 330, 270, 210 and 150 degrees.</summary>
    public int UpwindDirection => (7 - (int)Math.Floor(WindDirectionDegrees / 60) % 6) % 6;

    public Weather(double windDirectionDegrees, double windStrength, double coldStrength)
    {
        WindDirectionDegrees = windDirectionDegrees;
        WindHundredths = ToHundredths(windStrength);
        ColdHundredths = ToHundredths(coldStrength);
    }

    private static int ToHundredths(double strength)
    {
        if (!double.IsFinite(strength) || strength < 0 || strength > MaximumStrength)
        {
            throw new ArgumentOutOfRangeException(nameof(strength), strength, "Expected a factor between 0 and 2.");
        }
        return (int)Math.Round(strength * NormalHundredths, MidpointRounding.AwayFromZero);
    }
}
