using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Logger;

namespace PengSim.BL.Model;

/// <summary>
/// One simulation run: places the penguins, then moves them step by step and records every frame.
/// All randomness comes from <see cref="_random"/>, so the same parameters replay the same run.
/// </summary>
internal sealed class Simulation : ISimulation
{
    /// <summary>Leaves two cores free so the UI stays responsive.</summary>
    private static readonly ParallelOptions PlanningOptions = new()
    {
        MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount - 2)
    };

    private readonly IHexMap _map;

    /// <summary>The only random source of the run, seeded from the parameters.</summary>
    private readonly Random _random;

    /// <summary>The penguins in ID order, so penguin n is at index n - 1.</summary>
    private readonly List<IPenguin> _penguins = [];

    /// <summary>The order in which the penguins move, reshuffled every step.</summary>
    private readonly ushort[] _moveOrder;

    /// <summary>The recorded frames, starting with the initial placement.</summary>
    private readonly List<ISimulationStep> _frames = [];

    /// <summary>Logs the penguins' state.</summary>
    private readonly ISimulationLogger _logger;

    /// <summary>Every how many steps the state is logged; the last step is always logged.</summary>
    private readonly int _logInterval;

    /// <inheritdoc />
    public IReadOnlyList<ISimulationStep> Frames { get; }

    /// <inheritdoc />
    public ISimulationParameters Parameters { get; }

    /// <inheritdoc />
    public IReadOnlyDictionary<ushort, IPenguin> Penguins { get; }

    /// <inheritdoc />
    public IWeatherProvider Weather { get; }

    /// <summary>Places the penguins and records and logs them as frame zero.</summary>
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
        // 1. Snapshot of the colony at the start of the step.
        var start = _frames[^1].Positions;
        var weather = Weather.GetWeather(_frames.Count);
        var before = new StepState(_map, start, start.ToHashSet(), weather);

        // 2. Random draws in ID order, then every penguin ranks its wishes in parallel.
        foreach (var penguin in _penguins)
        {
            penguin.PrepareStep(_random);
        }

        var wishes = new IReadOnlyList<PenguinPosition>[_penguins.Count];
        Parallel.For(0, _penguins.Count, PlanningOptions, index =>
        {
            wishes[index] = _penguins[index].GetDesiredMoves(before);
        });

        // 3. Move one penguin after another.
        var (positions, occupied) = ResolveMoves(start, wishes);

        // 4. Every penguin sees where the colony ended up.
        var after = new StepState(_map, positions, occupied, weather);
        Parallel.For(0, _penguins.Count, PlanningOptions, index =>
        {
            _penguins[index].Settle(after);
        });

        // 5. Record and log.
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
    public void Dispose()
    {
        _logger.Dispose();
    }

    /// <summary>Creates a penguin on each drawn cell that is still empty and returns the start positions.</summary>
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

    /// <summary>Moves the penguins in shuffled order; each takes its first wish that is still free.</summary>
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

    /// <summary>Logs the step when it is due or the last one.</summary>
    private void LogIfDue(int step, Weather weather, IReadOnlyList<PenguinPosition> positions)
    {
        if (step % _logInterval != 0 && step != Parameters.SimulatedSteps)
        {
            return;
        }

        _logger.Log(step, weather, positions, Penguins);
    }
}
