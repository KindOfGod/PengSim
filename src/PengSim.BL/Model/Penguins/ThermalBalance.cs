using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>Body stores at the start or end of one simulation minute.</summary>
public readonly record struct BodyState(double MassKg, double CoreCelsius, double ReserveJoules);

/// <summary>Local conditions for the linear heating and direct upwind shielding variant.</summary>
public readonly record struct ThermalSite(
    double AirCelsius,
    double WindMetersPerSecond,
    int NeighborCount,
    double SolarWattsPerSquareMeter);

/// <summary>The physical and energy accounts of one minute at a particular site.</summary>
public readonly record struct MinuteBalance(
    BodyState Body,
    double EnergyJoules,
    double WalkJoules,
    double MetabolicWatts,
    double CoolingWatts,
    double LossWatts,
    double DesiredWatts);

/// <summary>A hypothetical move followed by standing at the destination for the remaining minutes.</summary>
public readonly record struct ThermalForecast(
    BodyState Body,
    double EnergyJoules,
    double WalkJoules,
    MinuteBalance First,
    bool IsAffordable,
    bool SurvivedHorizon)
{
    public double CoreError => Math.Abs(Body.CoreCelsius - ThermalBalance.TargetCelsius);
}

/// <summary>Implements the body-prognosis rule, in SI units, from the team's worked calculation.</summary>
public static class ThermalBalance
{
    public const double TargetCelsius = 36.9;
    public const double TickSeconds = 60.0;
    private const double ReferenceMassKg = 25.0;
    private const double CellSpacingMeters = 0.4;
    private const double TransportJoulesPerKgMeter = 8.52;
    private const double BodyHeatCapacity = 3350.0;
    private const double RegulationSeconds = 1800.0;
    private const double HeatFractionOfWalking = 0.80;
    private const double MinimumWattsPerKg = 1.2;
    private const double MaximumWattsPerKg = 4.0;
    private const double ExtraCoolingWattsPerKg = 1.5;
    private const double JoulesPerKgMassLoss = 25_500_000;
    private const double StillAirConductance = 1.051;
    private const double WindConductanceSlope = 0.0726;
    private const double NeighborWarmingFraction = 0.16;
    private const double DirectWindReduction = 0.75;
    private const double BasalEvaporationWatts = 5.76;
    private const double SolarAbsorptance = 0.55;
    private const double ProjectedAreaFraction = 0.25;
    private const double FullRingShadeFraction = 0.50;
    private static readonly double ReferenceArea = Area(ReferenceMassKg);

    public static BodyState InitialBody { get; } = new(ReferenceMassKg, 36.4, 60_000_000);

    public static ThermalSite Site(Weather weather, int neighborCount, bool upwindOccupied,
        double solarWattsPerSquareMeter = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(neighborCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(neighborCount, 6);
        var warming = NeighborWarmingFraction * (TargetCelsius - weather.TemperatureCelsius) * neighborCount / 6;
        var wind = weather.WindSpeedMetersPerSecond * (upwindOccupied ? 1 - DirectWindReduction : 1);
        return new ThermalSite(weather.TemperatureCelsius + warming, wind, neighborCount, solarWattsPerSquareMeter);
    }

    public static double MovementJoules(BodyState body)
    {
        return TransportJoulesPerKgMeter * body.MassKg * CellSpacingMeters;
    }

    /// <summary>Returns the result for an actual, affordable move or stay at the final occupancy.</summary>
    public static MinuteBalance Advance(BodyState body, ThermalSite site, bool moves)
    {
        var walk = moves ? MovementJoules(body) : 0;
        if (body.ReserveJoules < walk)
        {
            throw new InvalidOperationException("The remaining reserve cannot pay for this move.");
        }

        var area = Area(body.MassKg);
        var loss = DryLoss(site, body.CoreCelsius, area) + BasalEvaporationWatts * area / ReferenceArea;
        var heatCapacity = body.MassKg * BodyHeatCapacity;
        var coreGap = TargetCelsius - body.CoreCelsius;
        var rewarm = heatCapacity * coreGap / RegulationSeconds;
        var desired = loss + rewarm - HeatFractionOfWalking * walk / TickSeconds;
        var regulated = Math.Clamp(desired, MinimumWattsPerKg * body.MassKg, MaximumWattsPerKg * body.MassKg);
        var remainingAfterWalk = body.ReserveJoules - walk;
        var exhausted = regulated * TickSeconds >= remainingAfterWalk;
        var metabolic = exhausted ? remainingAfterWalk / TickSeconds : regulated;
        var cooling = Math.Clamp(metabolic - desired, 0, ExtraCoolingWattsPerKg * body.MassKg);
        // Equivalent to (metabolic + walking heat - loss - cooling) / heat capacity.
        // Exact regulation therefore gives equal forecast temperatures at equally attainable sites.
        var coreChange = coreGap * (TickSeconds / RegulationSeconds)
            + (metabolic - desired - cooling) * TickSeconds / heatCapacity;
        var energy = exhausted ? body.ReserveJoules : walk + metabolic * TickSeconds;
        var updated = new BodyState(body.MassKg - energy / JoulesPerKgMassLoss,
            body.CoreCelsius + coreChange, body.ReserveJoules - energy);
        return new MinuteBalance(updated, energy, walk, metabolic, cooling, loss, desired);
    }

    /// <summary>Projects the real minute update repeatedly on a copy, with one walk and fixed neighbors/weather.</summary>
    public static ThermalForecast Forecast(BodyState body, ThermalSite site, bool moves, int horizon)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(horizon);
        if (moves && MovementJoules(body) > body.ReserveJoules)
        {
            return new ThermalForecast(body, 0, 0, default, false, false);
        }

        var first = Advance(body, site, moves);
        var updated = first.Body;
        var energy = first.EnergyJoules;
        for (var minute = 1; minute < horizon && updated.ReserveJoules > 0; minute++)
        {
            var next = Advance(updated, site, false);
            energy += next.EnergyJoules;
            updated = next.Body;
        }

        return new ThermalForecast(updated, energy, first.WalkJoules, first, true, updated.ReserveJoules > 0);
    }

    /// <summary>Mean protection can be measured by comparing reference dry heat losses at equal mass and weather.</summary>
    public static double ReferenceProtectionWatts(BodyState body, ThermalSite site, Weather weather)
    {
        var area = Area(body.MassKg);
        var exposed = Site(weather, 0, false, site.SolarWattsPerSquareMeter);
        return Math.Max(0, DryLoss(exposed, TargetCelsius, area)) - Math.Max(0, DryLoss(site, TargetCelsius, area));
    }

    private static double Area(double massKg)
    {
        return 0.1 * Math.Pow(massKg, 2.0 / 3);
    }

    private static double DryLoss(ThermalSite site, double core, double area)
    {
        var conductance = StillAirConductance + WindConductanceSlope * site.WindMetersPerSecond;
        var solar = SolarAbsorptance * ProjectedAreaFraction * area * site.SolarWattsPerSquareMeter
            * (1 - FullRingShadeFraction * site.NeighborCount / 6);
        return area * conductance * (core - site.AirCelsius) - solar;
    }
}
