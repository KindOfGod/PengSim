using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Penguins;

/// <summary>
/// Kind 1: a penguin that collects warmth from its field. It stays while its field keeps it warm; otherwise it rates
/// the nearby fields, looks into the distance for a better field, walks along the huddle edge, or takes a random step.
/// </summary>
internal sealed class FinalPenguin(ushort id, HuddleHyperparameters settings) : Penguin(id)
{
    /// <summary>The number of rings around a field that count in its score, whatever the sight range.</summary>
    private const int Rings = 5;

    /// <summary>How much each flank of a ring's upwind slot counts for wind cover; the upwind slot counts fully.</summary>
    private const double FlankWeight = 0.25;

    /// <summary>The radius in which a penguin counts others to decide whether it stands in a crowd.</summary>
    private const ushort CrowdRadius = 2;

    /// <summary>How many of the cells within <see cref="CrowdRadius"/> must be occupied to make a crowd.</summary>
    private const int MinimumCrowd = 8;

    private static readonly IReadOnlyList<string> Columns = ["wellbeing", "acc_field_score", "field_score", "planning_stage"];

    /// <summary>The six neighbor directions, shuffled every step so equal choices are random.</summary>
    private readonly int[] _directions = [0, 1, 2, 3, 4, 5];

    /// <summary>The factor that shrinks the wellbeing every step, 0.5^(1/5), so an old score counts half after five steps.</summary>
    private static readonly double WellbeingDecay = Math.Pow(0.5, 1 / 5d);

    /// <summary>The plain sum of all field scores the penguin has stood on, logged as performance.</summary>
    private double _accFieldScore;

    /// <summary>The field scores the penguin has stood on, each shrunk by <see cref="WellbeingDecay"/> per step since.</summary>
    private double _wellbeing;

    /// <summary>The field score at the end of the last step.</summary>
    private double _lastScore;

    /// <summary>The step that decided the last move.</summary>
    private PlanningStage _stage;

    /// <inheritdoc />
    public override IReadOnlyList<string> StateColumns => Columns;

    /// <inheritdoc />
    public override void WriteState(Span<double> values)
    {
        values[0] = _wellbeing;
        values[1] = _accFieldScore;
        values[2] = _lastScore;
        values[3] = (int)_stage;
    }

    private protected override void PrepareStep(Random random)
    {
        random.Shuffle(_directions);
    }

    private protected override IReadOnlyList<PenguinPosition> RankMoves(StepState state)
    {
        // Let older field scores fade before the forecasts below use the wellbeing.
        _wellbeing = WellbeingDecay * _wellbeing;
        
        var here = PositionIn(state);
        var scoreHere = FieldScore(settings, state, here);
        
        var freeNeighbors = FreeNeighbors(state, here);
        
        // 0. Stay if the own field keeps the penguin warm or no neighbor is free.
        if (StaysWarm(scoreHere) || freeNeighbors.Count == 0)
        {
            _stage = PlanningStage.Stay;
            return [here];
        }
        
        // 1. Rate the nearby fields: step to the warmest neighbor that keeps the penguin warm.
        if (RateNearbyFields(state, here, freeNeighbors) is { } nearbyMoves)
        {
            _stage = PlanningStage.Local;
            return nearbyMoves;
        }

        var inCrowd = IsInCrowd(state, here);
        
        // 2. Look into the distance for a better field and take one step toward it.
        if (FindBetterField(state, here, inCrowd) is { } goal)
        {
            _stage = PlanningStage.Shelter;
            var nearestFreeNeighbor = StepToward(state, [.. freeNeighbors, here], goal);
            return [nearestFreeNeighbor, here];
        }

        // 3. Walk along the huddle edge.
        if (inCrowd)
        {
            _stage = PlanningStage.EdgeFollowing;
            return FindEdgeStep(state, here);
        }
        
        // 4. Take a random step to any neighbor, free or not, in this step's shuffled direction order.
        _stage = PlanningStage.Exploring;
        return [..ShuffledNeighbors(state, here), here];
    }
    
    /// <summary>Returns the moves if a free neighbor keeps the penguin warm, or null otherwise.</summary>
    private List<PenguinPosition>? RateNearbyFields(StepState state, PenguinPosition here,
        List<PenguinPosition> free)
    {
        var warmNeighbors = WarmNeighbors(state, here, free);
        return warmNeighbors.Count > 0 ? [..warmNeighbors, here] : null;
    }

    /// <summary>
    /// Returns the best-rated free field next to a visible bird that the penguin can reach over free fields, or null.
    /// In a crowd only fields that keep the penguin warm count.
    /// </summary>
    private PenguinPosition? FindBetterField(StepState state, PenguinPosition here, bool inCrowd)
    {
        PenguinPosition? best = null;
        var map = state.Map;

        // All penguins in sight. One ring less, so that their neighbor fields are still in sight.
        var cellsInSight = new PenguinPosition[map.CountCellsInRadius(settings.SightRange)];
        var cellCount = map.GetCellsInRadius(here, (ushort)(settings.SightRange - 1), cellsInSight);
        var visiblePenguins = cellsInSight[..cellCount].Where(state.Occupied.Contains);

        // The reachable free fields next to these penguins, each once. Distinct keeps the first occurrence in order.
        // A gap enclosed by the huddle is free but not reachable, so it is left out.
        var reachable = ReachableFreeFields(state, here);
        var candidates = visiblePenguins
            .SelectMany(penguin => Neighbors(map, penguin))
            .Where(reachable.Contains)
            .Distinct()
            .ToList();

        var bestScore = double.NegativeInfinity;
        foreach (var cell in candidates)
        {
            var score = FieldScore(settings, state, cell, without: here);
            if (inCrowd && !StaysWarm(score))
            {
                continue;
            }

            if (score <= bestScore)
            {
                continue;
            }
            
            best = cell;
            bestScore = score;
        }

        return best;
    }
    
    /// <summary>
    /// Returns the three downwind neighbors, occupied or not, the furthest downwind first, followed by the own field.
    /// Without wind the penguin stays.
    /// </summary>
    private static List<PenguinPosition> FindEdgeStep(StepState state, PenguinPosition here)
    {
        var weather = state.Weather;
        if (weather.WindHundredths == 0)
        {
            return [here];
        }

        // Skip the upwind direction and its two neighbor directions; the remaining three point downwind.
        var downwindCells = new List<PenguinPosition>(3);
        for (var offset = 2; offset <= 4; offset++)
        {
            var direction = (weather.UpwindDirection + offset) % 6;
            if (state.Map.GetCellInDirection(here, direction, 1) is { } cell)
            {
                downwindCells.Add(cell);
            }
        }

        // The wind direction is the bearing it blows from, so downwind is the negative projection.
        var sorted = downwindCells
            .OrderByDescending(cell => -state.Map.ProjectAlongBearing(here, cell, weather.WindDirectionDegrees))
            .ToList();
        sorted.Add(here);
        return sorted;
    }
    
    /// <summary>
    /// Returns every free field within sight that the penguin can walk to over free fields, found by a breadth-first
    /// search from its own field. Fields enclosed by other penguins are not reached.
    /// </summary>
    private HashSet<PenguinPosition> ReachableFreeFields(StepState state, PenguinPosition here)
    {
        var reachable = new HashSet<PenguinPosition>();
        var frontier = new Queue<PenguinPosition>();
        frontier.Enqueue(here);

        while (frontier.TryDequeue(out var cell))
        {
            foreach (var next in Neighbors(state.Map, cell))
            {
                var walkable = !state.Occupied.Contains(next) && state.Map.Distance(here, next) <= settings.SightRange;
                if (walkable && reachable.Add(next))
                {
                    frontier.Enqueue(next);
                }
            }
        }

        return reachable;
    }

    /// <summary>Whether at least <see cref="MinimumCrowd"/> cells within <see cref="CrowdRadius"/> are occupied.</summary>
    private static bool IsInCrowd(StepState state, PenguinPosition here)
    {
        var cells = new PenguinPosition[state.Map.CountCellsInRadius(CrowdRadius)];
        var count = state.Map.GetCellsInRadius(here, CrowdRadius, cells);
        return cells[..count].Count(state.Occupied.Contains) >= MinimumCrowd;
    }

    /// <summary>Returns the neighbor cells of a cell that lie on the map.</summary>
    private static PenguinPosition[] Neighbors(IHexMap map, PenguinPosition cell)
    {
        var neighbors = new PenguinPosition[6];
        var count = map.GetNeighbors(cell, neighbors);
        return neighbors[..count];
    }

    /// <summary>Returns the free neighbor closest to the goal, the first one on ties.</summary>
    private static PenguinPosition StepToward(StepState state, List<PenguinPosition> free, PenguinPosition goal)
    {
        return free.MinBy(cell => state.Map.SquaredEuclideanDistance(cell, goal));
    }
    
    private protected override void Settle(StepState state)
    {
        _lastScore = FieldScore(settings, state, PositionIn(state));
        _wellbeing += _lastScore;
        _accFieldScore += _lastScore;
    }
    
    /// <summary>Whether this score keeps the wellbeing positive over the forecast steps.</summary>
    private bool StaysWarm(double score)
    {
        return _wellbeing + settings.ForecastSteps * score > 0;
    }
    
    /// <summary>Returns the free neighbors in this step's shuffled direction order.</summary>
    private List<PenguinPosition> FreeNeighbors(StepState state, PenguinPosition here)
    {
        var free = new List<PenguinPosition>(6);
        foreach (var direction in _directions)
        {
            if (state.Map.GetCellInDirection(here, direction, 1) is { } cell 
                && !state.Occupied.Contains(cell))
            {
                free.Add(cell);
            }
        }

        return free;
    }

    /// <summary>Returns all neighbors on the map, free or occupied, in this step's shuffled direction order.</summary>
    private List<PenguinPosition> ShuffledNeighbors(StepState state, PenguinPosition here)
    {
        var neighbors = new List<PenguinPosition>(6);
        foreach (var direction in _directions)
        {
            if (state.Map.GetCellInDirection(here, direction, 1) is { } cell)
            {
                neighbors.Add(cell);
            }
        }

        return neighbors;
    }
    
    /// <summary>
    /// Rates the field over the five rings around it, whatever the sight range. Ring d counts 1/d². The bird
    /// <paramref name="without"/>, usually the rating penguin's own cell, counts as empty.
    /// </summary>
    private static double FieldScore(HuddleHyperparameters settings, StepState state, PenguinPosition cell,
        PenguinPosition? without = null)
    {
        if (settings.NeighborWeight == 0 && settings.WindWeight == 0)
        {
            return 0;
        }

        var (map, _, occupied, weather) = state;
        var (neighborShare, windShare) = settings.NormalizeWeights();
        var ring = new PenguinPosition[6 * Rings];

        var score = 0.0;
        for (ushort distance = 1; distance <= Rings; distance++)
        {
            // Neighbors: all 6d slots count. Off-map slots are missing from the ring, so they count as empty.
            var count = map.GetRing(cell, distance, ring);
            var taken = 0;
            foreach (var slot in ring[..count])
            {
                taken += IsTaken(slot);
            }

            var empty = 6 * distance - taken;
            var neighborValue = taken - weather.ColdStrength * empty;

            // Wind: the slot straight upwind counts 1, its two flanks 0.25 each. Off-map slots are open.
            var windValue = 0.0;
            if (weather.WindHundredths > 0)
            {
                var (front, left, right) = map.GetRingTriplet(cell, weather.UpwindDirection, distance);
                var covered = IsTaken(front) + FlankWeight * (IsTaken(left) + IsTaken(right));
                var open = 1 + 2 * FlankWeight - covered;
                windValue = covered - weather.WindStrength * open;
            }

            score += (neighborShare * neighborValue + windShare * windValue) / (distance * distance);
        }

        return score;

        int IsTaken(PenguinPosition? slot)
        {
            return slot is { } bird && bird != without && occupied.Contains(bird) ? 1 : 0;
        }
    }

    /// <summary>Returns the free neighbors that keep the penguin warm, warmest first.</summary>
    private List<PenguinPosition> WarmNeighbors(StepState state, PenguinPosition here, List<PenguinPosition> free)
    {
        // OrderByDescending is stable, so ties keep the shuffled direction order.
        return free
            .Select(cell => (Cell: cell, Score: FieldScore(settings, state, cell, without: here)))
            .Where(candidate => StaysWarm(candidate.Score))
            .OrderByDescending(candidate => candidate.Score)
            .Select(candidate => candidate.Cell)
            .ToList();
    }
}
