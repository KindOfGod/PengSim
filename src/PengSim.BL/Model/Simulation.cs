using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Logger;

namespace PengSim.BL.Model;

/// <summary>Owns the penguins, working occupancy, recorded positions, and state log of one run.</summary>
internal sealed class Simulation : ISimulation
{
    private const int ReservedPhysicalCores = 2;
    private static readonly ParallelOptions PlanningOptions = new()
    {
        MaxDegreeOfParallelism = Math.Max(1, PhysicalCoreCount.Detect() - ReservedPhysicalCores)
    };

    /// <summary>The map all penguins move on.</summary>
    private readonly IHexMap _map;

    /// <summary>
    /// The single source of randomness for this run, seeded from the parameters so the
    /// same parameters always give the same run. Every random draw must use it.
    /// </summary>
    private readonly Random _random;

    /// <summary>The penguin IDs in the order they move in the current step, reshuffled before each step.</summary>
    private readonly ushort[] _moveOrder;

    /// <summary>Draws the start cells of this run's penguins from <see cref="_random"/>.</summary>
    private readonly IPenguinDistribution _distribution;

    /// <summary>Creates the penguins of this run during placement.</summary>
    private readonly IPenguinFactory _penguinFactory;

    /// <summary>Logs the penguins' state of this run; does nothing for <see cref="LoggingKind.None"/>.</summary>
    private readonly ISimulationLogger _logger;

    /// <summary>Only steps that are a multiple of this, and the last step, are logged, so 1 logs every step.</summary>
    private readonly int _logInterval;

    /// <summary>The penguins by ID, starting at 1.</summary>
    private readonly Dictionary<ushort, IPenguin> _penguins = [];

    /// <summary>The cells occupied in the latest frame, updated while a step runs.</summary>
    private readonly HashSet<PenguinPosition> _occupiedCells = [];

    /// <summary>The placement positions, which frame zero shows.</summary>
    private readonly List<PenguinPosition> _initialPositions = [];

    /// <summary>The recorded frames, starting with the initial placement.</summary>
    private readonly List<ISimulationStep> _frames = [];

    private readonly IPreparedPenguin[] _preparedPenguins;

    private readonly IWellbeingPenguin[] _wellbeingPenguins;

    /// <inheritdoc />
    public IReadOnlyList<ISimulationStep> Frames { get; }

    /// <inheritdoc />
    public ISimulationParameters Parameters { get; }

    /// <inheritdoc />
    public IReadOnlyDictionary<ushort, IPenguin> Penguins { get; }

    /// <inheritdoc />
    public IWeatherProvider Weather { get; }

    /// <summary>
    /// Places penguins of the parameters' kind, created by <paramref name="penguinFactory"/>, on cells drawn from
    /// <paramref name="distribution"/>, as frame zero. Then creates the run's logger of
    /// <paramref name="loggingKind"/> through <paramref name="loggerFactory"/>, described by
    /// <paramref name="parameterCode"/>, and logs frame zero as step 0.
    /// Later steps are logged when they are a multiple of <paramref name="logInterval"/> or the last step.
    /// Expects validated parameters, a map of their sides, a random source seeded from their seed that
    /// <paramref name="distribution"/> also draws from, and a <paramref name="logInterval"/> of at least 1.
    /// </summary>
    public Simulation(
        ISimulationParameters parameters,
        IHexMap map,
        Random random,
        IPenguinDistribution distribution,
        IPenguinFactory penguinFactory,
        ISimulationLoggerFactory loggerFactory,
        LoggingKind loggingKind,
        int logInterval,
        string parameterCode)
    {
        Parameters = parameters;
        _logInterval = logInterval;
        _penguinFactory = penguinFactory;
        _map = map;
        _random = random;
        _distribution = distribution;
        _moveOrder = new ushort[parameters.PenguinPopulation];
        Weather = new WeatherProvider(parameters.WindDirection, parameters.WindSpeed, parameters.Temperature);

        _frames.Add(new SimulationStep(_map, _initialPositions.AsReadOnly()));
        Frames = _frames.AsReadOnly();
        Penguins = new ReadOnlyDictionary<ushort, IPenguin>(_penguins);
        PlacePenguins();
        _preparedPenguins = _penguins.Values.OfType<IPreparedPenguin>().OrderBy(penguin => penguin.Id).ToArray();

        _wellbeingPenguins = _preparedPenguins.OfType<IWellbeingPenguin>().ToArray();
        _logger = loggerFactory.Create(loggingKind, _penguins[1].StateColumns,
            new RunDescription(parameterCode, parameters, logInterval));
        LogIfDue(0, Weather.GetWeather(0), _frames[0].Positions);
    }

    /// <inheritdoc />
    public void Step()
    {
        var state = FreezeStepState();
        var preferences = PlanDesiredMoves(state.Frame, state.Weather);
        var positions = ResolveDesiredMoves(state.Frame.Positions, preferences);
        Parallel.For(0, _wellbeingPenguins.Length, PlanningOptions, index =>
        {
            var bird = _wellbeingPenguins[index];
            bird.Settle(_map, positions[bird.Id - 1], _occupiedCells, state.Weather);
        });
        RecordStep(positions, state.Weather);
    }

    /// <inheritdoc />
    public void Exec()
    {
        var recordedSteps = _frames.Count - 1;
        while (recordedSteps < Parameters.SimulatedSteps)
        {
            Step();
            recordedSteps++;
        }
    }

    /// <inheritdoc />
    /// <remarks>Waits until the logger has written every logged step and closed its file.</remarks>
    public void Dispose()
    {
        _logger.Dispose();
    }

    private (ISimulationStep Frame, Weather Weather) FreezeStepState()
    {
        return (_frames[^1], Weather.GetWeather(_frames.Count));
    }

    private IReadOnlyDictionary<ushort, DesiredMoves> PlanDesiredMoves(ISimulationStep start, Weather weather)
    {
        if (_preparedPenguins.Length > 0)
        {
            var targetScores = new ConcurrentDictionary<PenguinPosition, int>();
            foreach (var penguin in _preparedPenguins)
            {
                penguin.PrepareMoves(_occupiedCells, _random, targetScores);
            }
        }

        var ranked = new DesiredMoves[start.Positions.Count];
        Parallel.For(0, ranked.Length, PlanningOptions, index =>
        {
            var id = (ushort)(index + 1);
            ranked[index] = _penguins[id].GetDesiredMoves(start, weather);
        });

        var preferences = new Dictionary<ushort, DesiredMoves>(ranked.Length);
        for (var index = 0; index < ranked.Length; index++)
        {
            preferences.Add((ushort)(index + 1), ranked[index]);
        }

        return preferences;
    }

    private PenguinPosition[] ResolveDesiredMoves(
        IReadOnlyList<PenguinPosition> previous, IReadOnlyDictionary<ushort, DesiredMoves> preferences)
    {
        var positions = new PenguinPosition[previous.Count];
        _random.Shuffle(_moveOrder);
        foreach (var id in _moveOrder)
        {
            var index = id - 1;
            positions[index] = ApplyFirstAvailableMove(previous[index], preferences[id]);
        }

        return positions;
    }

    private PenguinPosition ApplyFirstAvailableMove(PenguinPosition current, DesiredMoves moves)
    {
        ReadOnlySpan<PenguinPosition?> choices =
            [moves.First, moves.Second, moves.Third, moves.Fourth, moves.Fifth, moves.Sixth, moves.Seventh];
        foreach (var choice in choices)
        {
            if (choice == current)
            {
                return current;
            }

            if (choice is { } destination && _occupiedCells.Add(destination))
            {
                _occupiedCells.Remove(current);
                return destination;
            }
        }

        throw new InvalidOperationException("The preferences must include the penguin's current cell.");
    }

    private void RecordStep(PenguinPosition[] positions, Weather weather)
    {
        var recordedPositions = Array.AsReadOnly(positions);
        _frames.Add(new SimulationStep(_map, recordedPositions));
        LogIfDue(_frames.Count - 1, weather, recordedPositions);
    }

    /// <summary>
    /// Logs <paramref name="step"/> when it is a multiple of <see cref="_logInterval"/> or the last step of
    /// the run, so the final state is always in the log. Skipped steps never reach the logger, so they cost no
    /// state copy.
    /// </summary>
    private void LogIfDue(int step, Weather weather, IReadOnlyList<PenguinPosition> positions)
    {
        if (step % _logInterval != 0 && step != Parameters.SimulatedSteps)
        {
            return;
        }

        _logger.Log(step, weather, positions, Penguins);
    }

    /// <summary>
    /// Brute-force placement: draws cells from the run's distribution and keeps those
    /// that are still empty, until the population is placed.
    /// </summary>
    private void PlacePenguins()
    {
        while (_penguins.Count < Parameters.PenguinPopulation)
        {
            var position = _distribution.Sample();
            if (!_occupiedCells.Add(position))
            {
                continue;
            }

            var id = (ushort)(_penguins.Count + 1);
            var penguin = _penguinFactory.Create(Parameters.PenguinKind, id, Parameters.Hyperparameters);
            _penguins.Add(id, penguin);
            _initialPositions.Add(position);
            _moveOrder[id - 1] = id;
        }
    }
}
