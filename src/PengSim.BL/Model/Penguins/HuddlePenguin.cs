using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Penguins;

/// <summary>
/// Kind 1, the huddle rule. A penguin collects warmth ("wellbeing") from where it stands, rated by
/// <see cref="HuddleScoring.FieldScore"/>. Each step it asks, in this order:
/// <list type="number">
/// <item>Will I stay warm enough here? Then stay.</item>
/// <item>Am I boxed in? Then stay.</item>
/// <item>Is a free neighbor cell warm enough? Then go to the best one.</item>
/// <item>Is there a warmer free spot next to a visible group? Then walk toward it (shelter).</item>
/// <item>Do I stand in a crowd? Then walk downwind along the group's edge (edge following).</item>
/// <item>Otherwise walk to any free neighbor (exploring).</item>
/// </list>
/// </summary>
internal sealed class HuddlePenguin(ushort id, HuddleHyperparameters settings) : Penguin(id)
{
    /// <summary>The radius in which a penguin counts the others to decide whether it stands in a crowd.</summary>
    private const int CrowdRadius = 2;

    /// <summary>From this many other penguins within <see cref="CrowdRadius"/> on, a penguin stands in a crowd.</summary>
    private const int MinimumCrowd = 8;

    /// <summary>Guards the downwind comparison in <see cref="FollowGroupEdge"/> against floating-point noise.</summary>
    private const double ProjectionTolerance = 1e-9;

    /// <summary>The names of the values <see cref="WriteState"/> logs.</summary>
    private static readonly IReadOnlyList<string> Columns = ["wellbeing", "field_score", "planning_stage"];

    /// <summary>
    /// The six neighbor directions in the order the penguin tries them. It is shuffled every step, so a penguin
    /// has no favorite direction when several cells are equally good.
    /// </summary>
    private readonly int[] _directions = [0, 1, 2, 3, 4, 5];

    /// <summary>The sum of all field scores the penguin has stood on so far.</summary>
    private double _wellbeing;

    /// <summary>The field score of the cell the penguin ended the last step on.</summary>
    private double _lastScore;

    /// <summary>Which rule decided the last move, logged for analysis.</summary>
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

    /// <summary>Adds the warmth of the cell the penguin ended the step on to its wellbeing.</summary>
    private protected override void Settle(StepState state)
    {
        _lastScore = HuddleScoring.FieldScore(settings, state, PositionIn(state));
        _wellbeing += _lastScore;
    }

    private protected override IReadOnlyList<PenguinPosition> RankMoves(StepState state)
    {
        var here = PositionIn(state);
        var scoreHere = HuddleScoring.FieldScore(settings, state, here);
        _stage = PlanningStage.Local;

        // 1. Warm enough here: stay.
        if (StaysWarm(scoreHere))
        {
            return [here];
        }

        // 2. No free neighbor: stay.
        var free = FreeNeighbors(state, here);
        if (free.Count == 0)
        {
            return [here];
        }

        // 3. Some free neighbors are warm enough: try them best first, else stay.
        var warmNeighbors = WarmNeighbors(state, here, free);
        if (warmNeighbors.Count > 0)
        {
            return [..warmNeighbors, here];
        }

        // 4. and 5. Head for a warmer spot next to a visible group. A penguin in a crowd that can step downwind
        // along the group edge only takes spots that keep it warm, and otherwise takes that edge step. All other
        // penguins are still gathering and take any warmer spot, even next to single birds.
        var edgeStep = IsInCrowd(state, here) ? FollowGroupEdge(state, here, free) : null;
        if (HasExposureContrast(state) &&
            FindShelterStep(state, here, scoreHere, free, gathering: edgeStep is null) is { } shelterStep)
        {
            _stage = PlanningStage.Shelter;
            return [shelterStep, here];
        }

        if (edgeStep is { } edge)
        {
            _stage = PlanningStage.EdgeFollowing;
            return [edge, here];
        }

        // 6. Nothing better in sight: explore.
        _stage = PlanningStage.Exploring;
        return [..free, here];
    }

    /// <summary>Whether standing on a field with this score for the next few steps keeps the wellbeing positive.</summary>
    private bool StaysWarm(double score)
    {
        return _wellbeing + settings.ForecastSteps * score > 0;
    }

    /// <summary>Returns the free neighbor cells in this step's shuffled direction order.</summary>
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

    /// <summary>
    /// Returns the free neighbors that would keep the penguin warm, best first. Each is rated as the penguin would
    /// find it after the move: without itself.
    /// </summary>
    private List<PenguinPosition> WarmNeighbors(StepState state, PenguinPosition here, List<PenguinPosition> free)
    {
        // OrderByDescending is stable, so equally warm cells keep the shuffled direction order.
        return free
            .Select(cell => (Cell: cell, Score: HuddleScoring.FieldScore(settings, state, cell, without: here)))
            .Where(candidate => StaysWarm(candidate.Score))
            .OrderByDescending(candidate => candidate.Score)
            .Select(candidate => candidate.Cell)
            .ToList();
    }

    /// <summary>Whether at least <see cref="MinimumCrowd"/> other penguins stand within <see cref="CrowdRadius"/>.</summary>
    private bool IsInCrowd(StepState state, PenguinPosition here)
    {
        var radius = (ushort)Math.Min(CrowdRadius, (int)settings.SightRange);
        var nearby = CellsAround(state.Map, here, radius).Count(cell => state.Occupied.Contains(cell));
        return nearby >= MinimumCrowd;
    }

    /// <summary>
    /// Returns the free neighbor that moves the penguin furthest downwind while it keeps touching the group,
    /// meaning a neighbor bird that has another bird next to it. Returns null without wind or such a step.
    /// </summary>
    private static PenguinPosition? FollowGroupEdge(StepState state, PenguinPosition here, List<PenguinPosition> free)
    {
        var (map, _, occupied, weather) = state;
        if (weather.WindHundredths == 0)
        {
            return null;
        }

        // The neighbor birds that are part of a group, not just standing alone next to this penguin.
        var groupContacts = Neighbors(map, here)
            .Where(bird => occupied.Contains(bird))
            .Where(bird => Neighbors(map, bird).Any(other => other != here && occupied.Contains(other)))
            .ToList();

        PenguinPosition? best = null;
        var bestProgress = ProjectionTolerance;
        foreach (var cell in free)
        {
            // How far the step goes downwind, the opposite of the bearing the wind comes from.
            var progress = -map.ProjectAlongBearing(here, cell, weather.WindDirectionDegrees);
            var touchesGroup = groupContacts.Any(contact => map.Distance(cell, contact) == 1);
            if (progress > bestProgress + ProjectionTolerance && touchesGroup)
            {
                best = cell;
                bestProgress = progress;
            }
        }

        return best;
    }

    /// <summary>Whether cells can differ in warmth at all; without any weight that applies, every cell rates the same.</summary>
    private bool HasExposureContrast(StepState state)
    {
        return settings.NeighborWeight != 0 || (settings.WindWeight != 0 && state.Weather.WindHundredths != 0);
    }

    /// <summary>
    /// Picks the best spot next to a visible group (see <see cref="ShelterTargets"/>) and returns the free
    /// neighbor that leads toward it, or null when no spot is warmer than <paramref name="scoreHere"/>.
    /// While <paramref name="gathering"/>, single birds count as a group, and spots that are warmer but still too
    /// cold count as well. Otherwise only spots that keep the penguin warm count.
    /// </summary>
    private PenguinPosition? FindShelterStep(StepState state, PenguinPosition here, double scoreHere,
        List<PenguinPosition> free, bool gathering)
    {
        var map = state.Map;
        PenguinPosition? best = null;
        (int, double, int, ushort, ushort) bestRank = default;
        foreach (var target in ShelterTargets(state, here, gathering))
        {
            // Rated as if the penguin had already left its cell.
            var score = HuddleScoring.FieldScoreWithout(settings, state, target, here);
            var staysWarm = StaysWarm(score);
            if (score <= scoreHere || (!gathering && !staysWarm))
            {
                continue;
            }

            // Smallest rank wins: spots that keep it warm, then the warmest incl. lee, then the closest. The
            // coordinates only make ties deterministic.
            var rating = score + LeewardBonus(state, here, target);
            var rank = (staysWarm ? 0 : 1, -rating, map.Distance(here, target), target.Q, target.R);
            if (best is null || rank.CompareTo(bestRank) < 0)
            {
                best = target;
                bestRank = rank;
            }
        }

        // Step to the free neighbor closest to the target, the first in direction order on ties.
        return best is { } goal ? free.MinBy(cell => map.SquaredEuclideanDistance(cell, goal)) : null;
    }

    /// <summary>
    /// Returns the free cells within sight that border a visible group: a bird within sight that has another
    /// bird within sight next to it. While <paramref name="gathering"/>, cells next to single birds count too.
    /// </summary>
    private HashSet<PenguinPosition> ShelterTargets(StepState state, PenguinPosition here, bool gathering)
    {
        var (map, _, occupied, _) = state;
        var sight = settings.SightRange;
        var targets = new HashSet<PenguinPosition>();
        foreach (var bird in CellsAround(map, here, sight))
        {
            if (!occupied.Contains(bird))
            {
                continue;
            }

            var birdNeighbors = Neighbors(map, bird);
            var inGroup = birdNeighbors.Any(other => other != here && occupied.Contains(other) && map.Distance(here, other) <= sight);
            if (!gathering && !inGroup)
            {
                continue;
            }

            foreach (var cell in birdNeighbors)
            {
                if (!occupied.Contains(cell) && map.Distance(here, cell) <= sight)
                {
                    targets.Add(cell);
                }
            }
        }

        return targets;
    }

    /// <summary>
    /// A bonus for a cell with more birds upwind of it than downwind, so penguins prefer the lee of a group. It
    /// compares the upwind and downwind cell, each with its two side cells, over all <see cref="HuddleScoring.Rings"/>
    /// rings with the same 1/d² weights as the field score. It is zero without wind, without wind weight, or when the
    /// cell is not in the lee.
    /// </summary>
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

        return Math.Max(0, balance) * settings.WindWeight;

        // The front cell counts fully and each side cell a quarter, like the wind in the field score.
        double Cover((PenguinPosition? Front, PenguinPosition? Left, PenguinPosition? Right) cells)
        {
            return IsOtherBird(cells.Front) + HuddleScoring.FlankWeight * (IsOtherBird(cells.Left) + IsOtherBird(cells.Right));
        }

        int IsOtherBird(PenguinPosition? cell)
        {
            return cell is { } bird && bird != here && occupied.Contains(bird) ? 1 : 0;
        }
    }

    /// <summary>Returns the on-map cells 1 to <paramref name="radius"/> steps away from <paramref name="center"/>.</summary>
    private static PenguinPosition[] CellsAround(IHexMap map, PenguinPosition center, ushort radius)
    {
        var cells = new PenguinPosition[map.CountCellsInRadius(radius)];
        var count = map.GetCellsInRadius(center, radius, cells);
        return cells[..count];
    }

    /// <summary>Returns the on-map neighbors of <paramref name="cell"/>.</summary>
    private static PenguinPosition[] Neighbors(IHexMap map, PenguinPosition cell)
    {
        var neighbors = new PenguinPosition[6];
        var count = map.GetNeighbors(cell, neighbors);
        return neighbors[..count];
    }
}
