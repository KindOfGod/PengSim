using System.Collections.ObjectModel;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Logger;

namespace PengSim.BL.Model;

/// <summary>
/// One simulation run: places the penguins, moves them step by step, and records every frame.
/// </summary>
/// <remarks>
/// A step works in five phases:
/// <list type="number">
/// <item>Every penguin draws its random numbers, one after another in ID order.</item>
/// <item>Every penguin ranks where it wants to go. They all look at the same start-of-step snapshot, so this
/// runs in parallel and the result does not depend on the thread timing.</item>
/// <item>The penguins move one by one in a freshly shuffled order. Each takes its best wish that is still free.</item>
/// <item>Every penguin sees where the colony ended up, for example to update its wellbeing.</item>
/// <item>The new positions are recorded as the next frame and logged when due.</item>
/// </list>
/// All randomness comes from <see cref="_random"/>, which is seeded from the parameters, so the same parameters
/// always replay the same run.
/// </remarks>
internal sealed class Simulation : ISimulation
{
    /// <summary>Planning leaves two cores free, so the UI stays responsive during a run.</summary>
    private static readonly ParallelOptions PlanningOptions = new()
    {
        MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount - 2)
    };

    /// <summary>The map all penguins move on.</summary>
    private readonly IHexMap _map;

    /// <summary>The single source of randomness for this run. Every random draw must use it, in a fixed order.</summary>
    private readonly Random _random;

    /// <summary>The penguins in ID order, so penguin n is at index n - 1, like its position in every frame.</summary>
    private readonly List<IPenguin> _penguins = [];

    /// <summary>
    /// The IDs in the order the penguins move. It is shuffled again before each step, starting from the
    /// previous step's order.
    /// </summary>
    private readonly ushort[] _moveOrder;

    /// <summary>The recorded frames, starting with the initial placement.</summary>
    private readonly List<ISimulationStep> _frames = [];

    /// <summary>Logs the penguins' state; does nothing for <see cref="LoggingKind.None"/>.</summary>
    private readonly ISimulationLogger _logger;

    /// <summary>Only steps that are a multiple of this, and the last step, are logged, so 1 logs every step.</summary>
    private readonly int _logInterval;

    /// <inheritdoc />
    public IReadOnlyList<ISimulationStep> Frames { get; }

    /// <inheritdoc />
    public ISimulationParameters Parameters { get; }

    /// <inheritdoc />
    public IReadOnlyDictionary<ushort, IPenguin> Penguins { get; }

    /// <inheritdoc />
    public IWeatherProvider Weather { get; }

    /// <summary>
    /// Places the penguins on cells drawn from <paramref name="distribution"/>, records them as frame zero, and
    /// logs frame zero as step 0. Expects validated parameters, a map of their sides, a random source seeded from
    /// their seed that <paramref name="distribution"/> also draws from, and a <paramref name="logInterval"/> of at
    /// least 1. The logger of <paramref name="loggingKind"/> describes the run by <paramref name="parameterCode"/>.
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
        _map = map;
        _random = random;
        _logInterval = logInterval;
        _moveOrder = new ushort[parameters.PenguinPopulation];
        Weather = new WeatherProvider(parameters.WindDirection, parameters.WindSpeed, parameters.Temperature);
        Frames = _frames.AsReadOnly();

        var startPositions = PlacePenguins(distribution, penguinFactory);
        Penguins = _penguins.ToDictionary(penguin => penguin.Id).AsReadOnly();
        _frames.Add(new SimulationStep(_map, startPositions.AsReadOnly()));

        _logger = loggerFactory.Create(loggingKind, _penguins[0].StateColumns,
            new RunDescription(parameterCode, parameters, logInterval));
        LogIfDue(0, Weather.GetWeather(0), startPositions);
    }

    /// <inheritdoc />
    public void Step()
    {
        // Phase 1: the colony at the start of the step. The new frame's index decides the weather.
        var start = _frames[^1].Positions;
        var weather = Weather.GetWeather(_frames.Count);
        var before = new StepState(_map, start, start.ToHashSet(), weather);

        // Phase 2: random draws in ID order, then every penguin ranks its wishes from the same snapshot.
        foreach (var penguin in _penguins)
        {
            penguin.PrepareStep(_random);
        }

        var wishes = new IReadOnlyList<PenguinPosition>[_penguins.Count];
        Parallel.For(0, _penguins.Count, PlanningOptions, index =>
        {
            wishes[index] = _penguins[index].GetDesiredMoves(before);
        });

        // Phase 3: move one penguin after another.
        var (positions, occupied) = ResolveMoves(start, wishes);

        // Phase 4: every penguin sees the final positions of this step.
        var after = new StepState(_map, positions, occupied, weather);
        Parallel.For(0, _penguins.Count, PlanningOptions, index =>
        {
            _penguins[index].Settle(after);
        });

        // Phase 5: record and log.
        _frames.Add(new SimulationStep(_map, Array.AsReadOnly(positions)));
        LogIfDue(_frames.Count - 1, weather, positions);
    }

    /// <inheritdoc />
    public void Exec()
    {
        while (_frames.Count - 1 < Parameters.SimulatedSteps)
        {
            Step();
        }
    }

    /// <inheritdoc />
    /// <remarks>Waits until the logger has written every logged step and closed its file.</remarks>
    public void Dispose()
    {
        _logger.Dispose();
    }

    /// <summary>
    /// Draws start cells from <paramref name="distribution"/> and creates a penguin on each cell that is still
    /// empty, until the population is placed. Returns the start positions in ID order.
    /// </summary>
    private List<PenguinPosition> PlacePenguins(IPenguinDistribution distribution, IPenguinFactory penguinFactory)
    {
        var positions = new List<PenguinPosition>();
        var occupied = new HashSet<PenguinPosition>();
        while (positions.Count < Parameters.PenguinPopulation)
        {
            var cell = distribution.Sample();
            if (!occupied.Add(cell))
            {
                continue;
            }

            var id = (ushort)(positions.Count + 1);
            _penguins.Add(penguinFactory.Create(Parameters.PenguinKind, id, Parameters.Hyperparameters));
            _moveOrder[id - 1] = id;
            positions.Add(cell);
        }

        return positions;
    }

    /// <summary>
    /// Moves the penguins one by one in a freshly shuffled order. Each penguin takes the first of its wishes
    /// that is free at its turn, or stays when it reaches its own cell. A cell left by an earlier penguin is
    /// free for later ones. Returns the new positions in ID order and the cells they occupy.
    /// </summary>
    private (PenguinPosition[] Positions, HashSet<PenguinPosition> Occupied) ResolveMoves(
        IReadOnlyList<PenguinPosition> start, IReadOnlyList<PenguinPosition>[] wishes)
    {
        var positions = start.ToArray();
        var occupied = start.ToHashSet();
        _random.Shuffle(_moveOrder);
        foreach (var id in _moveOrder)
        {
            var index = id - 1;
            var here = positions[index];
            foreach (var wish in wishes[index])
            {
                if (wish == here)
                {
                    break;
                }

                if (occupied.Add(wish))
                {
                    occupied.Remove(here);
                    positions[index] = wish;
                    break;
                }
            }
        }

        return (positions, occupied);
    }

    /// <summary>
    /// Logs <paramref name="step"/> when it is a multiple of <see cref="_logInterval"/> or the last step of the
    /// run, so the final state is always in the log.
    /// </summary>
    private void LogIfDue(int step, Weather weather, IReadOnlyList<PenguinPosition> positions)
    {
        if (step % _logInterval != 0 && step != Parameters.SimulatedSteps)
        {
            return;
        }

        _logger.Log(step, weather, positions, Penguins);
    }
}
