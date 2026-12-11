using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>Ranks neighboring sites by their thermal benefit and accounts for the minute actually spent there.</summary>
public sealed class ThermalPenguin : Penguin, ISettledPenguin
{
    private const int StagnationMinutes = 5;
    private const double LowerThermoneutralCelsius = -10;
    private const double UpperThermoneutralCelsius = 20;
    private const double FluxRoundoffWatts = 1e-8;
    private static readonly IReadOnlyList<string> Columns = Array.AsReadOnly(new[]
    {
        "mass_kg", "core_c", "reserve_j", "rule", "neighbors", "cell_air_c", "cell_wind_m_s",
        "loss_w", "metabolic_w", "cooling_w", "walk_j", "spent_j", "stagnant_ticks"
    });

    private readonly int[] _directionOrder = [0, 1, 2, 3, 4, 5];
    private readonly ThermalRuleSettings _settings;
    private IReadOnlySet<PenguinPosition>? _occupied;
    private BodyState _body;
    private MinuteBalance _minute;
    private ThermalSite _site;
    private Weather _lastWeather;
    private int _neighborMask;
    private int _stagnantMinutes;
    private int _plannedRule;
    private int _appliedRule;
    private PenguinPosition? _preferred;

    /// <inheritdoc />
    public override IReadOnlyList<string> StateColumns => Columns;

    /// <summary>Starts a bird at 30 kg and its reference temperature with a reserve of 60 MJ.</summary>
    public ThermalPenguin(ushort id) : this(id, new BodyState(30, ThermalBalance.TargetCelsius, 60_000_000))
    {
    }

    /// <summary>Starts a bird with the run's FF1 rules and the standard initial body.</summary>
    public ThermalPenguin(ushort id, ThermalRuleSettings settings)
        : this(id, new BodyState(30, ThermalBalance.TargetCelsius, 60_000_000), settings)
    {
    }

    /// <summary>Starts a bird at a specified mass, core temperature and energy reserve.</summary>
    public ThermalPenguin(ushort id, BodyState initialBody) : this(id, initialBody, ThermalRuleSettings.Default)
    {
    }

    /// <summary>Uses the run's rules for planning and settlement.</summary>
    public ThermalPenguin(ushort id, BodyState initialBody, ThermalRuleSettings settings) : base(id)
    {
        if (!double.IsFinite(initialBody.MassKg) || initialBody.MassKg <= 0 ||
            !double.IsFinite(initialBody.CoreCelsius) || !double.IsFinite(initialBody.ReserveJoules) ||
            initialBody.ReserveJoules < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(initialBody));
        }

        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();
        _settings = settings;
        _body = initialBody;
    }

    /// <inheritdoc />
    public override void WriteState(Span<double> values)
    {
        ReadOnlySpan<double> row = [_body.MassKg, _body.CoreCelsius, _body.ReserveJoules, _appliedRule,
            _site.NeighborCount, _site.AirCelsius, _site.WindMetersPerSecond, _minute.LossWatts,
            _minute.MetabolicWatts, _minute.CoolingWatts, _minute.WalkJoules, _minute.EnergyJoules, _stagnantMinutes];
        row.CopyTo(values);
    }

    /// <inheritdoc />
    void ISettledPenguin.ObservePosition(IHexMap map, PenguinPosition? previous, PenguinPosition current,
        IReadOnlySet<PenguinPosition> occupied, Weather weather, Random random)
    {
        _occupied = occupied;
        var upwind = ThermalDirections.Upwind(weather.WindDirectionDegrees);
        _site = ThermalMovement.Sense(map, current, current, occupied, weather, upwind, out var mask, _settings);
        if (previous is { } origin)
        {
            var moved = origin != current;
            _minute = ThermalBalance.Advance(_body, _site, moved);
            _body = _minute.Body;
            _appliedRule = AppliedRule(current, moved);
            UpdateStagnation(moved, mask, weather);
        }

        _neighborMask = mask;
        _lastWeather = weather;
        // Settlement runs in ID order, so parallel planners can break ties without touching the run's RNG.
        random.Shuffle(_directionOrder);
    }

    private protected override DesiredMoves RankMoves(ISimulationStep start, Weather weather)
    {
        var occupied = _occupied ?? throw new InvalidOperationException("The penguin must be placed before it can move.");
        var explore = _stagnantMinutes >= StagnationMinutes && _lastWeather == weather;
        var choices = ThermalMovement.Rank(start.Map, start.Positions[Id - 1], occupied, weather, _body, explore,
            _directionOrder, out _plannedRule, _settings);
        _preferred = choices.First;
        return choices;
    }

    private int AppliedRule(PenguinPosition current, bool moved)
    {
        if (!moved)
        {
            return 1;
        }
        if (_plannedRule == 1 && current != _preferred)
        {
            return 2;
        }
        return _plannedRule;
    }

    private void UpdateStagnation(bool moved, int mask, Weather weather)
    {
        var imbalance = _minute.MetabolicWatts - _minute.DesiredWatts - _minute.CoolingWatts;
        var exposed = _site.NeighborCount == 0 &&
            _site.AirCelsius is < LowerThermoneutralCelsius or > UpperThermoneutralCelsius;
        if (moved || (!exposed && Math.Abs(imbalance) <= FluxRoundoffWatts))
        {
            _stagnantMinutes = 0;
            return;
        }

        _stagnantMinutes = _neighborMask == mask && _lastWeather == weather ? _stagnantMinutes + 1 : 1;
    }
}
