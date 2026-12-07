using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>Tracks a single body and chooses between local thermal gain, directional detours and exploration.</summary>
public sealed class ThermalPenguin : Penguin, IThermalPenguin
{
    private const double LowerThermoneutralCelsius = -10;
    private const double UpperThermoneutralCelsius = 20;
    private const double FluxRoundoffWatts = 1e-8;
    private static readonly IReadOnlyList<string> Columns = Array.AsReadOnly(new[]
    {
        "mass_kg", "core_c", "reserve_j", "rule", "neighbors", "cell_air_c", "cell_wind_m_s",
        "loss_w", "metabolic_w", "cooling_w", "walk_j", "spent_j", "protection_w",
        "forecast_spent_j", "forecast_core_error_k", "stagnant_ticks", "random_moves_left"
    });

    private BodyState _body;
    private MinuteBalance _lastMinute;
    private ThermalSite _lastSite;
    private Weather _lastWeather;
    private int _lastMask;
    private int _stagnantTicks;
    private int _randomMovesLeft;
    private int _rule;
    private double _forecastJoules;
    private double _forecastError;
    private double _protectionWatts;

    /// <inheritdoc />
    public override IReadOnlyList<string> StateColumns => Columns;

    /// <inheritdoc />
    public bool IsExhausted => _body.ReserveJoules <= 0;

    /// <summary>Creates a penguin with the initial state of the colony experiment.</summary>
    public ThermalPenguin(ushort id) : this(id, new BodyState(30, ThermalBalance.TargetCelsius, 60_000_000))
    {
    }

    /// <summary>Creates a penguin with a specified initial state, for example the worked 25 kg reference bird.</summary>
    public ThermalPenguin(ushort id, BodyState initialBody) : base(id)
    {
        if (!double.IsFinite(initialBody.MassKg) || initialBody.MassKg <= 0 ||
            !double.IsFinite(initialBody.CoreCelsius) || !double.IsFinite(initialBody.ReserveJoules) ||
            initialBody.ReserveJoules < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(initialBody));
        }
        _body = initialBody;
    }

    /// <inheritdoc />
    public void InitializeSite(IHexMap map, PenguinPosition current, IReadOnlySet<PenguinPosition> occupied, Weather weather)
    {
        var upwind = ThermalDirections.Upwind(weather.WindDirectionDegrees);
        _lastSite = ThermalMovement.Sense(map, current, current, occupied, weather, upwind, out _lastMask);
        _lastWeather = weather;
        _protectionWatts = ThermalBalance.ReferenceProtectionWatts(_body, _lastSite, weather);
    }

    /// <inheritdoc />
    public PenguinPosition ChooseMove(IHexMap map, PenguinPosition current, IReadOnlySet<PenguinPosition> occupied,
        Weather weather, ThermalRuleSettings settings, Random random)
    {
        Span<ThermalMovement.Option> options = stackalloc ThermalMovement.Option[7];
        var count = ThermalMovement.Evaluate(map, current, occupied, weather, _body, settings.Horizon, options);
        var upwind = ThermalDirections.Upwind(weather.WindDirectionDegrees);
        ThermalMovement.Sense(map, current, current, occupied, weather, upwind, out var currentMask);
        // Earlier movers may already have changed the situation since last settlement.
        var unchanged = _stagnantTicks >= settings.StagnationSteps && _lastWeather == weather && currentMask == _lastMask;
        var explore = _randomMovesLeft > 0 || unchanged;
        var index = ThermalMovement.Select(options[..count], map, occupied, settings.SearchRadius, explore, random, out _rule);
        if (_rule == 4)
        {
            _randomMovesLeft = (_randomMovesLeft > 0 ? _randomMovesLeft : settings.RandomSteps) - 1;
        }
        _forecastJoules = options[index].EnergyJoules;
        _forecastError = options[index].CoreError;
        return options[index].Position;
    }

    /// <inheritdoc />
    public void Settle(IHexMap map, PenguinPosition previous, PenguinPosition destination,
        IReadOnlySet<PenguinPosition> occupied, Weather weather)
    {
        var upwind = ThermalDirections.Upwind(weather.WindDirectionDegrees);
        // The focal bird occupies its destination now. A different bird may legitimately occupy the old cell.
        _lastSite = ThermalMovement.Sense(map, destination, destination, occupied, weather, upwind, out var mask);
        var moved = destination != previous;
        _lastMinute = ThermalBalance.Advance(_body, _lastSite, moved);
        _protectionWatts = ThermalBalance.ReferenceProtectionWatts(_body, _lastSite, weather);
        _body = _lastMinute.Body;
        if (moved || !IsPoorSite())
        {
            _stagnantTicks = 0;
        }
        else
        {
            _stagnantTicks = _lastMask == mask && _lastWeather == weather ? _stagnantTicks + 1 : 1;
        }
        _lastMask = mask;
        _lastWeather = weather;
    }

    /// <inheritdoc />
    public override void WriteState(Span<double> values)
    {
        ReadOnlySpan<double> row = [_body.MassKg, _body.CoreCelsius, _body.ReserveJoules, _rule,
            _lastSite.NeighborCount, _lastSite.AirCelsius, _lastSite.WindMetersPerSecond, _lastMinute.LossWatts,
            _lastMinute.MetabolicWatts, _lastMinute.CoolingWatts, _lastMinute.WalkJoules, _lastMinute.EnergyJoules,
            _protectionWatts, _forecastJoules, _forecastError, _stagnantTicks, _randomMovesLeft];
        row.CopyTo(values);
    }

    private protected override DesiredMoves RankMoves(ISimulationStep start, Weather weather)
    {
        // The internal snapshot-ranking API gives the baseline, one-minute thermal order.
        // The live engine uses ChooseMove so collision detours and seeded exploration see current occupancy.
        Span<ThermalMovement.Option> options = stackalloc ThermalMovement.Option[7];
        var occupied = start.Positions.ToHashSet();
        var current = start.Positions[Id - 1];
        var count = ThermalMovement.Evaluate(start.Map, current, occupied, weather, _body, 1, options);
        options[..count].Sort((left, right) =>
        {
            var cost = left.CompareCost(right);
            return cost == 0 ? left.Direction.CompareTo(right.Direction) : cost;
        });
        Span<PenguinPosition?> ordered = stackalloc PenguinPosition?[7];
        ordered.Clear();
        for (var index = 0; index < count; index++)
        {
            ordered[index] = options[index].Position;
        }
        return (ordered[0], ordered[1], ordered[2], ordered[3], ordered[4], ordered[5], ordered[6]);
    }

    private bool IsPoorSite()
    {
        var unmetFlux = _lastMinute.MetabolicWatts - _lastMinute.DesiredWatts - _lastMinute.CoolingWatts;
        var thermallyExposed = _lastSite.AirCelsius is < LowerThermoneutralCelsius or > UpperThermoneutralCelsius;
        return Math.Abs(unmetFlux) > FluxRoundoffWatts || (_lastSite.NeighborCount == 0 && thermallyExposed);
    }
}
