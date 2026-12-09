using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;
using RankedCandidate = (double Primary, double Secondary, int NeighborIndex);

namespace PengSim.BL.Model.Penguins;

/// <summary>
/// A penguin that keeps its body temperature in a comfort range. Occupied neighbor cells warm it and free sides
/// cool it, more so when they face the wind. Depending on its temperature it stays, leaves the crowd, follows the
/// group, or moves downwind along its neighbors. src/Doc/penguin_behavior.md describes the rules.
/// </summary>
public sealed class HuddlingPenguin : Penguin
{
    private const string BodyTemperatureColumn = "peng_body_temp";
    private const string TemperatureChangeColumn = "peng_body_temp_change";

    /// <summary>The body temperature every penguin starts with, in °C.</summary>
    private const double InitialBodyTemperature = 36.9;

    /// <summary>The lower end of the comfort range, in °C.</summary>
    private const double ComfortMinimum = 36.5;

    /// <summary>The upper end of the comfort range, in °C.</summary>
    private const double ComfortMaximum = 37.5;

    /// <summary>The body temperature never falls below this, in °C.</summary>
    private const double CriticalMinimum = 35.0;

    /// <summary>The body temperature never rises above this, in °C.</summary>
    private const double CriticalMaximum = 39.0;

    /// <summary>The temperature a free side loses heat against the air from, in °C.</summary>
    private const double ReferenceTemperature = 37.0;

    /// <summary>The smallest gap to the air a free side loses heat over, in K, so free sides cool in any weather.</summary>
    private const double MinimumAirTemperatureGap = 1.0;

    /// <summary>The warming per occupied side and step, in K.</summary>
    private const double GainPerOccupiedSide = 0.006;

    /// <summary>The cooling per free side, step and kelvin of gap to the air.</summary>
    private const double LossPerFreeSidePerKelvin = 1.5e-4;

    /// <summary>How much a side facing straight into the wind loses on top, per meter per second of wind.</summary>
    private const double WindLossPerMeterPerSecond = 0.1;

    /// <summary>How far, in hex steps, a penguin without neighbors sees other penguins.</summary>
    private const int PerceptionRadius = 10;

    private const int MaxNeighbors = 6;
    private const int MaxChoices = MaxNeighbors + 1;

    private double _bodyTemperature = InitialBodyTemperature;
    private double _temperatureChange;

    /// <inheritdoc />
    public override IReadOnlyList<string> StateColumns => [BodyTemperatureColumn, TemperatureChangeColumn];

    internal HuddlingPenguin(ushort id) : base(id)
    {
    }

    /// <inheritdoc />
    public override void WriteState(Span<double> values)
    {
        values[0] = _bodyTemperature;
        values[1] = _temperatureChange;
    }

    private protected override DesiredMoves RankMoves(
        ISimulationStep start, IReadOnlySet<PenguinPosition> occupied, Weather weather)
    {
        var map = start.Map;
        var current = start.Positions[Id - 1];
        Span<PenguinPosition> neighbors = stackalloc PenguinPosition[MaxNeighbors];
        neighbors = neighbors[..map.GetNeighbors(current, neighbors)];
        var around = new Surroundings
        {
            Map = map, Current = current, Neighbors = neighbors, Occupied = occupied
        };
        var occupiedNeighbors = CountOthersAround(around, current);
        UpdateBodyTemperature(around, occupiedNeighbors, weather);

        if (IsComfortableOrRecovering())
        {
            return StayPut(current);
        }

        if (IsTooWarm())
        {
            return MoveAwayFromOthers(around, occupiedNeighbors);
        }

        if (occupiedNeighbors == 0)
        {
            return MoveTowardGroup(around);
        }

        return MoveDownwindAlongNeighbors(around, weather);
    }

    private void UpdateBodyTemperature(in Surroundings around, int occupiedNeighbors, Weather weather)
    {
        _temperatureChange = CalculateTemperatureChange(around, occupiedNeighbors, weather);
        _bodyTemperature = Math.Clamp(_bodyTemperature + _temperatureChange, CriticalMinimum, CriticalMaximum);
    }

    private bool IsComfortableOrRecovering()
    {
        var isComfortable = _bodyTemperature is >= ComfortMinimum and <= ComfortMaximum;
        var isWarmingUp = _bodyTemperature < ComfortMinimum && _temperatureChange > 0;
        var isCoolingDown = _bodyTemperature > ComfortMaximum && _temperatureChange < 0;
        return isComfortable || isWarmingUp || isCoolingDown;
    }

    private bool IsTooWarm()
    {
        return _bodyTemperature > ComfortMaximum;
    }

    /// <summary>Rule 2: prefers neighbor cells with fewer other penguins around than the current cell.</summary>
    private static DesiredMoves MoveAwayFromOthers(in Surroundings around, int occupiedNeighbors)
    {
        Span<RankedCandidate> candidates = stackalloc RankedCandidate[MaxNeighbors];
        var count = 0;
        for (var index = 0; index < around.Neighbors.Length; index++)
        {
            var othersAround = CountOthersAround(around, around.Neighbors[index]);
            if (othersAround < occupiedNeighbors)
            {
                candidates[count] = (othersAround, 0, index);
                count++;
            }
        }

        return RankBeforeStaying(candidates[..count], around);
    }

    /// <summary>Rule 3: ranks every neighbor cell by its distance to the group nearby, or to the map center.</summary>
    private static DesiredMoves MoveTowardGroup(in Surroundings around)
    {
        var target = FindGroupCenterOrMapCenter(around);
        Span<RankedCandidate> candidates = stackalloc RankedCandidate[MaxNeighbors];
        for (var index = 0; index < around.Neighbors.Length; index++)
        {
            var cell = around.Neighbors[index];
            candidates[index] = (around.Map.Distance(cell, target), around.Map.SquaredEuclideanDistance(cell, target), index);
        }

        return RankBeforeStaying(candidates[..around.Neighbors.Length], around);
    }

    /// <summary>
    /// Rule 4: prefers downwind neighbor cells next to other penguins, the most neighbors first. Without wind,
    /// every neighbor cell next to other penguins counts.
    /// </summary>
    private static DesiredMoves MoveDownwindAlongNeighbors(in Surroundings around, Weather weather)
    {
        var isCalm = IsCalm(weather);
        Span<RankedCandidate> candidates = stackalloc RankedCandidate[MaxNeighbors];
        var count = 0;
        for (var index = 0; index < around.Neighbors.Length; index++)
        {
            var cell = around.Neighbors[index];
            var othersAround = CountOthersAround(around, cell);
            var downwind = isCalm ? 0 : DownwindComponent(around, cell, weather);
            if (othersAround > 0 && (isCalm || downwind > 0))
            {
                candidates[count] = (-othersAround, -downwind, index);
                count++;
            }
        }

        return RankBeforeStaying(candidates[..count], around);
    }

    private static PenguinPosition FindGroupCenterOrMapCenter(in Surroundings around)
    {
        Span<PenguinPosition> nearby = stackalloc PenguinPosition[around.Map.CountCellsInRadius(PerceptionRadius)];
        var cellCount = around.Map.GetCellsInRadius(around.Current, PerceptionRadius, nearby);
        var others = nearby[..KeepOccupied(nearby[..cellCount], around.Occupied)];
        if (others.IsEmpty)
        {
            return around.Map.Center;
        }

        var groupCenter = around.Map.GetCentroid(others);
        return groupCenter == around.Current ? around.Map.Center : groupCenter;
    }

    /// <summary>Moves the occupied cells to the front of <paramref name="cells"/> and returns their count.</summary>
    private static int KeepOccupied(Span<PenguinPosition> cells, IReadOnlySet<PenguinPosition> occupied)
    {
        var count = 0;
        foreach (var cell in cells)
        {
            if (occupied.Contains(cell))
            {
                cells[count] = cell;
                count++;
            }
        }

        return count;
    }

    /// <summary>Counts the occupied neighbor cells of <paramref name="cell"/>, leaving out this penguin's cell.</summary>
    private static int CountOthersAround(in Surroundings around, PenguinPosition cell)
    {
        Span<PenguinPosition> cellNeighbors = stackalloc PenguinPosition[MaxNeighbors];
        var neighborCount = around.Map.GetNeighbors(cell, cellNeighbors);
        var others = 0;
        foreach (var neighbor in cellNeighbors[..neighborCount])
        {
            if (neighbor != around.Current && around.Occupied.Contains(neighbor))
            {
                others++;
            }
        }

        return others;
    }

    private static double CalculateTemperatureChange(in Surroundings around, int occupiedNeighbors, Weather weather)
    {
        var gain = GainPerOccupiedSide * occupiedNeighbors;
        return gain - CalculateLossOverFreeSides(around, weather);
    }

    /// <summary>
    /// Sums the loss over all six sides, then removes the sides that occupied neighbors cover. Sides at the map's
    /// edge have no neighbor cell and therefore always count as free.
    /// </summary>
    private static double CalculateLossOverFreeSides(in Surroundings around, Weather weather)
    {
        var loss = 0.0;
        foreach (var sideDirection in around.Map.NeighborDirections)
        {
            loss += CalculateSideLoss(sideDirection, weather);
        }

        foreach (var neighbor in around.Neighbors)
        {
            if (around.Occupied.Contains(neighbor))
            {
                loss -= CalculateSideLoss(around.Map.GetCartesianOffset(around.Current, neighbor), weather);
            }
        }

        return loss;
    }

    private static double CalculateSideLoss((double East, double North) sideDirection, Weather weather)
    {
        var windExposure = Math.Max(0, UpwindComponent(sideDirection, weather));
        var windFactor = 1 + WindLossPerMeterPerSecond * weather.WindSpeedMetersPerSecond * windExposure;
        return LossPerFreeSidePerKelvin * CalculateAirTemperatureGap(weather) * windFactor;
    }

    private static double CalculateAirTemperatureGap(Weather weather)
    {
        return Math.Max(MinimumAirTemperatureGap, ReferenceTemperature - weather.TemperatureCelsius);
    }

    private static double DownwindComponent(in Surroundings around, PenguinPosition cell, Weather weather)
    {
        return -UpwindComponent(around.Map.GetCartesianOffset(around.Current, cell), weather);
    }

    /// <summary>
    /// Returns how far <paramref name="direction"/> points toward where the wind comes from: 1 straight into the
    /// wind, -1 straight downwind. The wind direction is a compass angle, clockwise from north.
    /// </summary>
    private static double UpwindComponent((double East, double North) direction, Weather weather)
    {
        var windFromRadians = double.DegreesToRadians(weather.WindDirectionDegrees);
        return direction.East * Math.Sin(windFromRadians) + direction.North * Math.Cos(windFromRadians);
    }

    private static bool IsCalm(Weather weather)
    {
        return weather.WindSpeedMetersPerSecond <= 0;
    }

    private static DesiredMoves StayPut(PenguinPosition current)
    {
        return (current, null, null, null, null, null, null);
    }

    /// <summary>
    /// Sorts the candidates by their primary key, then their secondary key, then the fixed neighbor order,
    /// and returns them followed by the current cell. The remaining choices stay null.
    /// </summary>
    private static DesiredMoves RankBeforeStaying(Span<RankedCandidate> candidates, in Surroundings around)
    {
        candidates.Sort();
        Span<PenguinPosition?> choices = stackalloc PenguinPosition?[MaxChoices];
        choices.Clear();
        for (var rank = 0; rank < candidates.Length; rank++)
        {
            choices[rank] = around.Neighbors[candidates[rank].NeighborIndex];
        }

        choices[candidates.Length] = around.Current;
        return (choices[0], choices[1], choices[2], choices[3], choices[4], choices[5], choices[6]);
    }

    /// <summary>What a penguin sees of the start of the step: the map, its cell, its neighbor cells and occupancy.</summary>
    private readonly ref struct Surroundings
    {
        public required IHexMap Map { get; init; }

        public required PenguinPosition Current { get; init; }

        public required ReadOnlySpan<PenguinPosition> Neighbors { get; init; }

        public required IReadOnlySet<PenguinPosition> Occupied { get; init; }
    }
}
