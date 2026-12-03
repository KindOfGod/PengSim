using System.Collections.ObjectModel;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Parameters;
using PengSim.BL.Model.Penguins;

namespace PengSim.BL.Model;

/// <summary>Owns the penguins, working occupancy, and recorded positions of one run.</summary>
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

    /// <summary>The kind every penguin in this run is created as.</summary>
    private readonly PenguinKind _penguinKind;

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
    /// Validates the parameters, creates the map, and places penguins of <paramref name="penguinKind"/>
    /// as frame zero. Throws an <see cref="ArgumentException"/> when the parameters are invalid.
    /// </summary>
    public Simulation(ISimulationParameters parameters, PenguinKind penguinKind)
    {
        parameters.Validate();
        Parameters = parameters;
        _penguinKind = penguinKind;
        _map = new HexMap(parameters.SideA, parameters.SideB, parameters.SideC);
        _random = new Random(parameters.Seed);
        _moveOrder = new ushort[parameters.PenguinPopulation];
        Weather = new WeatherProvider(parameters.WindDirection, parameters.WindSpeed, parameters.Temperature);

        _frames.Add(new SimulationStep(_map, _initialPositions.AsReadOnly()));
        Frames = _frames.AsReadOnly();
        Penguins = new ReadOnlyDictionary<ushort, IPenguin>(_penguins);
        PlacePenguins();
    }

    /// <inheritdoc />
    public void Step()
    {
        var state = FreezeStepState();
        var preferences = PlanDesiredMoves(state.Frame, state.Weather);
        var positions = ResolveDesiredMoves(state.Frame.Positions, preferences);
        RecordStep(positions);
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

    private (ISimulationStep Frame, Weather Weather) FreezeStepState()
    {
        return (_frames[^1], Weather.GetWeather(_frames.Count));
    }

    private IReadOnlyDictionary<ushort, DesiredMoves> PlanDesiredMoves(ISimulationStep start, Weather weather)
    {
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

    private void RecordStep(PenguinPosition[] positions)
    {
        _frames.Add(new SimulationStep(_map, Array.AsReadOnly(positions)));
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
            if (!_occupiedCells.Contains(position))
            {
                AddPenguin(position);
            }
        }
    }

    /// <summary>
    /// Adds a penguin with the next ID at <paramref name="position"/> in frame zero.
    /// Throws when a step was already recorded, the population limit is reached,
    /// or the cell is off the map or occupied.
    /// </summary>
    private void AddPenguin(PenguinPosition position)
    {
        if (_frames.Count > 1)
        {
            throw new InvalidOperationException("Place penguins before the first iteration.");
        }

        if (_penguins.Count >= ISimulationEngine.MaxPenguins)
        {
            throw new InvalidOperationException($"A simulation supports at most {ISimulationEngine.MaxPenguins} penguins.");
        }

        if (!_map.Contains(position.Q, position.R))
        {
            throw new ArgumentOutOfRangeException(nameof(position), position, "The cell is not on the map.");
        }

        if (!_occupiedCells.Add(position))
        {
            throw new InvalidOperationException("The cell already contains a penguin.");
        }

        var id = (ushort)(_penguins.Count + 1);
        _penguins.Add(id, PenguinFactory.Instance.Create(_penguinKind, id));
        _initialPositions.Add(position);
        _moveOrder[id - 1] = id;
    }
}
