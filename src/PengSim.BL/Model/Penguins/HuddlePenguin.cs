using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Penguins;

/// <summary>
/// Kind 1: a penguin that collects warmth from its field and moves in four steps: rate the nearby fields,
/// look into the distance for a better field, walk along the huddle edge, or take a random step.
/// </summary>
internal sealed class HuddlePenguin(ushort id, HuddleHyperparameters settings) : Penguin(id)
{
    /// <summary>The radius in which a penguin counts others to decide whether it stands in a crowd.</summary>
    private const int CrowdRadius = 2;

    /// <summary>The number of other penguins within <see cref="CrowdRadius"/> that make a crowd.</summary>
    private const int MinimumCrowd = 8;

    /// <summary>Guards the downwind comparison against floating-point noise.</summary>
    private const double ProjectionTolerance = 1e-9;

    private static readonly IReadOnlyList<string> Columns = ["wellbeing", "field_score", "planning_stage"];

    /// <summary>The six neighbor directions, shuffled every step so equal choices are random.</summary>
    private readonly int[] _directions = [0, 1, 2, 3, 4, 5];

    /// <summary>The sum of all field scores the penguin has stood on.</summary>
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
        values[1] = _lastScore;
        values[2] = (int)_stage;
    }

    private protected override void PrepareStep(Random random)
    {
        random.Shuffle(_directions);
    }

    private protected override void Settle(StepState state)
    {
        _lastScore = HuddleScoring.FieldScore(settings, state, PositionIn(state));
        _wellbeing += _lastScore;
    }

    private protected override IReadOnlyList<PenguinPosition> RankMoves(StepState state)
    {
        var here = PositionIn(state);
        var scoreHere = HuddleScoring.FieldScore(settings, state, here);
        var free = FreeNeighbors(state, here);

        // 1. Rate the nearby fields: stay or step to a warm neighbor.
        if (RateNearbyFields(state, here, scoreHere, free) is { } nearbyMoves)
        {
            _stage = PlanningStage.Local;
            return nearbyMoves;
        }

        // The edge step is needed first: a penguin that can follow the edge is pickier about distant fields.
        var edgeStep = FindEdgeStep(state, here, free);

        // 2. Look into the distance for a better field.
        if (FindBetterField(state, here, scoreHere, picky: edgeStep is not null) is { } goal)
        {
            _stage = PlanningStage.Shelter;
            return [StepToward(state, free, goal), here];
        }

        // 3. Walk along the huddle edge.
        if (edgeStep is { } edge)
        {
            _stage = PlanningStage.EdgeFollowing;
            return [edge, here];
        }

        // 4. Take a random step.
        _stage = PlanningStage.Exploring;
        return [..free, here];
    }

    /// <summary>Returns the moves if staying or a neighbor keeps the penguin warm, or null otherwise.</summary>
    private List<PenguinPosition>? RateNearbyFields(StepState state, PenguinPosition here, double scoreHere,
        List<PenguinPosition> free)
    {
        if (StaysWarm(scoreHere) || free.Count == 0)
        {
            return [here];
        }

        var warmNeighbors = WarmNeighbors(state, here, free);
        return warmNeighbors.Count > 0 ? [..warmNeighbors, here] : null;
    }

    /// <summary>Returns the best visible field next to a group that is warmer than the current one, or null.</summary>
    private PenguinPosition? FindBetterField(StepState state, PenguinPosition here, double scoreHere, bool picky)
    {
        if (!FieldsDifferInWarmth(state))
        {
            return null;
        }

        PenguinPosition? best = null;
        (int, double, int, ushort, ushort) bestRank = default;
        foreach (var target in VisibleGroupEdges(state, here, includeLoneBirds: !picky))
        {
            var score = HuddleScoring.FieldScoreWithout(settings, state, target, here);
            if (score <= scoreHere || (picky && !StaysWarm(score)))
            {
                continue;
            }

            var rank = RankField(state, here, target, score);
            if (best is null || rank.CompareTo(bestRank) < 0)
            {
                best = target;
                bestRank = rank;
            }
        }

        return best;
    }

    /// <summary>Returns the downwind step along the group edge for a penguin in a crowd, or null.</summary>
    private PenguinPosition? FindEdgeStep(StepState state, PenguinPosition here, List<PenguinPosition> free)
    {
        if (!IsInCrowd(state, here) || state.Weather.WindHundredths == 0)
        {
            return null;
        }

        var contacts = GroupContacts(state, here);
        PenguinPosition? best = null;
        var bestProgress = ProjectionTolerance;
        foreach (var cell in free)
        {
            var progress = DownwindProgress(state, here, cell);
            var touchesGroup = contacts.Any(contact => state.Map.Distance(cell, contact) == 1);
            if (progress > bestProgress + ProjectionTolerance && touchesGroup)
            {
                best = cell;
                bestProgress = progress;
            }
        }

        return best;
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
            if (state.Map.GetCellInDirection(here, direction, 1) is { } cell && !state.Occupied.Contains(cell))
            {
                free.Add(cell);
            }
        }

        return free;
    }

    /// <summary>Returns the free neighbors that keep the penguin warm, warmest first.</summary>
    private List<PenguinPosition> WarmNeighbors(StepState state, PenguinPosition here, List<PenguinPosition> free)
    {
        // OrderByDescending is stable, so ties keep the shuffled direction order.
        return free
            .Select(cell => (Cell: cell, Score: HuddleScoring.FieldScore(settings, state, cell, without: here)))
            .Where(candidate => StaysWarm(candidate.Score))
            .OrderByDescending(candidate => candidate.Score)
            .Select(candidate => candidate.Cell)
            .ToList();
    }

    /// <summary>Whether any weight applies, so that fields can differ in warmth at all.</summary>
    private bool FieldsDifferInWarmth(StepState state)
    {
        return settings.NeighborWeight != 0 || (settings.WindWeight != 0 && state.Weather.WindHundredths != 0);
    }

    /// <summary>Returns the free visible cells next to a group, or next to any bird when lone birds count.</summary>
    private HashSet<PenguinPosition> VisibleGroupEdges(StepState state, PenguinPosition here, bool includeLoneBirds)
    {
        var (map, _, occupied, _) = state;
        var targets = new HashSet<PenguinPosition>();
        foreach (var bird in CellsAround(map, here, settings.SightRange).Where(occupied.Contains))
        {
            var birdNeighbors = Neighbors(map, bird);
            var inGroup = birdNeighbors.Any(other => other != here && occupied.Contains(other) && CanSee(state, here, other));
            if (includeLoneBirds || inGroup)
            {
                targets.UnionWith(birdNeighbors.Where(cell => !occupied.Contains(cell) && CanSee(state, here, cell)));
            }
        }

        return targets;
    }

    /// <summary>Ranks a field, smaller is better: keeps warm first, then warmest including lee, then closest.</summary>
    private (int, double, int, ushort, ushort) RankField(StepState state, PenguinPosition here, PenguinPosition target,
        double score)
    {
        var rating = score + LeewardBonus(state, here, target);
        return (StaysWarm(score) ? 0 : 1, -rating, state.Map.Distance(here, target), target.Q, target.R);
    }

    /// <summary>Returns a bonus for fields with more birds upwind than downwind over all five rings.</summary>
    private double LeewardBonus(StepState state, PenguinPosition here, PenguinPosition target)
    {
        var (map, _, occupied, weather) = state;
        if (weather.WindHundredths == 0 || settings.WindWeight == 0)
        {
            return 0;
        }

        var upwindDirection = weather.UpwindDirection;
        var downwindDirection = (upwindDirection + 3) % 6;
        var balance = 0.0;
        for (ushort distance = 1; distance <= HuddleScoring.Rings; distance++)
        {
            var upwind = Cover(map.GetRingTriplet(target, upwindDirection, distance));
            var downwind = Cover(map.GetRingTriplet(target, downwindDirection, distance));
            balance += (upwind - downwind) * HuddleScoring.RingWeight(distance);
        }

        return Math.Max(0, balance) * settings.NormalizeWeights().Wind;

        double Cover((PenguinPosition? Front, PenguinPosition? Left, PenguinPosition? Right) cells)
        {
            return IsOtherBird(cells.Front) + HuddleScoring.FlankWeight * (IsOtherBird(cells.Left) + IsOtherBird(cells.Right));
        }

        int IsOtherBird(PenguinPosition? cell)
        {
            return cell is { } bird && bird != here && occupied.Contains(bird) ? 1 : 0;
        }
    }

    /// <summary>Whether enough other penguins stand close by.</summary>
    private bool IsInCrowd(StepState state, PenguinPosition here)
    {
        var radius = (ushort)Math.Min(CrowdRadius, (int)settings.SightRange);
        return CellsAround(state.Map, here, radius).Count(state.Occupied.Contains) >= MinimumCrowd;
    }

    private bool CanSee(StepState state, PenguinPosition here, PenguinPosition cell)
    {
        return state.Map.Distance(here, cell) <= settings.SightRange;
    }

    /// <summary>Returns the free neighbor closest to the goal, the first one on ties.</summary>
    private static PenguinPosition StepToward(StepState state, List<PenguinPosition> free, PenguinPosition goal)
    {
        return free.MinBy(cell => state.Map.SquaredEuclideanDistance(cell, goal));
    }

    /// <summary>Returns the neighbor birds that touch another bird, so they belong to a group.</summary>
    private static List<PenguinPosition> GroupContacts(StepState state, PenguinPosition here)
    {
        var (map, _, occupied, _) = state;
        return Neighbors(map, here)
            .Where(occupied.Contains)
            .Where(bird => Neighbors(map, bird).Any(other => other != here && occupied.Contains(other)))
            .ToList();
    }

    /// <summary>Returns how far a step from here to the cell goes downwind.</summary>
    private static double DownwindProgress(StepState state, PenguinPosition here, PenguinPosition cell)
    {
        return -state.Map.ProjectAlongBearing(here, cell, state.Weather.WindDirectionDegrees);
    }

    private static PenguinPosition[] CellsAround(IHexMap map, PenguinPosition center, ushort radius)
    {
        var cells = new PenguinPosition[map.CountCellsInRadius(radius)];
        var count = map.GetCellsInRadius(center, radius, cells);
        return cells[..count];
    }

    private static PenguinPosition[] Neighbors(IHexMap map, PenguinPosition cell)
    {
        var neighbors = new PenguinPosition[6];
        var count = map.GetNeighbors(cell, neighbors);
        return neighbors[..count];
    }
}
