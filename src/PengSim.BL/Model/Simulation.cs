using System.Collections.ObjectModel;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Logger;
using PengSim.BL.Model.Parameters;

namespace PengSim.BL.Model;

/// <summary>Owns the penguins, working occupancy, recorded positions, and state log of one run.</summary>
internal sealed class Simulation : ISimulation
{
    /// <summary>The map all penguins move on.</summary>
    private readonly IHexMap _map;

    /// <summary>
    /// The single source of randomness for this run, seeded from the parameters so the
    /// same parameters always give the same run. Every random draw must use it.
    /// </summary>
    private readonly Random _random;

    /// <summary>The penguin IDs in the order they move in the current step, reshuffled before each step.</summary>
    private readonly ushort[] _moveOrder;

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

    /// <inheritdoc />
    public IReadOnlyList<ISimulationStep> Frames { get; }

    /// <inheritdoc />
    public ISimulationParameters Parameters { get; }

    /// <inheritdoc />
    public IReadOnlyDictionary<ushort, IPenguin> Penguins { get; }

    /// <inheritdoc />
    public IWeatherProvider Weather { get; }

    /// <summary>
    /// Validates the parameters, creates the map, and places penguins of the parameters' kind, created by
    /// <paramref name="penguinFactory"/>, as frame zero. Then creates the run's logger of
    /// <paramref name="loggingKind"/> through <paramref name="loggerFactory"/> and logs frame zero as step 0.
    /// Later steps are logged when they are a multiple of <paramref name="logInterval"/> or the last step.
    /// Throws an <see cref="ArgumentException"/> when the parameters are invalid or
    /// <paramref name="logInterval"/> is less than 1.
    /// </summary>
    public Simulation(
        ISimulationParameters parameters,
        IPenguinFactory penguinFactory,
        ISimulationLoggerFactory loggerFactory,
        LoggingKind loggingKind,
        int logInterval)
    {
        parameters.Validate();
        ArgumentOutOfRangeException.ThrowIfLessThan(logInterval, 1);
        Parameters = parameters;
        _logInterval = logInterval;
        _penguinFactory = penguinFactory;
        _map = new HexMap(parameters.SideA, parameters.SideB, parameters.SideC);
        _random = new Random(parameters.Seed);
        _moveOrder = new ushort[parameters.PenguinPopulation];
        Weather = new WeatherProvider(parameters.WindDirection, parameters.WindSpeed, parameters.Temperature);

        _frames.Add(new SimulationStep(_map, _initialPositions.AsReadOnly()));
        Frames = _frames.AsReadOnly();
        Penguins = new ReadOnlyDictionary<ushort, IPenguin>(_penguins);
        PlacePenguins();

        _logger = loggerFactory.Create(loggingKind, _penguins[1].StateColumns);
        LogIfDue(0, Weather.GetWeather(0), _frames[0].Positions);
    }

    /// <inheritdoc />
    public void Step()
    {
        var previousPositions = _frames[^1].Positions;
        var weather = Weather.GetWeather(_frames.Count);
        var nextPositions = new PenguinPosition[previousPositions.Count];
        _random.Shuffle(_moveOrder);
        foreach (var id in _moveOrder)
        {
            var index = id - 1;
            var current = previousPositions[index];
            var destination = _penguins[id].Move(current, _map, _occupiedCells, weather);
            if (current != destination)
            {
                _occupiedCells.Remove(current);
                _occupiedCells.Add(destination);
            }

            nextPositions[index] = destination;
        }

        var recordedPositions = Array.AsReadOnly(nextPositions);
        _frames.Add(new SimulationStep(_map, recordedPositions));
        
        LogIfDue(_frames.Count - 1, weather, recordedPositions);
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
    /// Brute-force placement: draws seeded random cells on the map and keeps those
    /// that are still empty, until the population is placed.
    /// </summary>
    private void PlacePenguins()
    {
        if (Parameters.PenguinDistribution != PenguinDistribution.Uniform)
        {
            throw new NotSupportedException($"Distribution {Parameters.PenguinDistribution} is not implemented.");
        }

        while (_penguins.Count < Parameters.PenguinPopulation)
        {
            var position = _map.GetRandomPosition(_random);
            if (!_occupiedCells.Add(position))
            {
                continue;
            }

            var id = (ushort)(_penguins.Count + 1);
            var penguin = _penguinFactory.Create(Parameters.PenguinKind, id);
            _penguins.Add(id, penguin);
            _initialPositions.Add(position);
            _moveOrder[id - 1] = id;
        }
    }
}
