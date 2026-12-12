using System.Buffers;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>
/// Kind 1, the huddle rule. A bird accumulates wellbeing from the shelter of its field. It stays, or steps to a
/// neighbor, while its forecast stays positive. Otherwise it gathers first and then follows the group edge: outside a
/// crowd it heads for any better cell next to a visible bird; in a crowd it only accepts cells that keep its wellbeing
/// positive and else follows the group edge downwind. Without either it explores a free neighbor in its seeded
/// direction order.
/// </summary>
internal sealed class HuddlePenguin(ushort id, HuddleHyperparameters hyperparameters) : Penguin(id), IWellbeingPenguin
{
    /// <summary>The radius in which a bird counts the others to decide whether it stands in a crowd.</summary>
    private const int CrowdRadius = 2;

    /// <summary>The number of other birds within <see cref="CrowdRadius"/> from which a bird follows the group edge.</summary>
    private const int MinimumCrowd = 8;

    /// <summary>The most cells a visible-bird buffer may hold on the stack, 4 KB, before it is rented instead.</summary>
    private const int MaxStackCells = 1024;
    private static readonly IReadOnlyList<string> Columns =
        Array.AsReadOnly(new[] { "wellbeing", "field_score", "planning_stage" });
    private readonly int[] _directions = [0, 1, 2, 3, 4, 5];
    private IReadOnlySet<PenguinPosition>? _occupied;
    private long _wellbeing;
    private int _lastScore;
    private PlanningStage _stage;

    /// <inheritdoc />
    public override IReadOnlyList<string> StateColumns => Columns;

    /// <inheritdoc />
    public override void WriteState(Span<double> values)
    {
        values[0] = (double)_wellbeing / HuddleScoring.Scale;
        values[1] = (double)_lastScore / HuddleScoring.Scale;
        values[2] = (int)_stage;
    }

    /// <inheritdoc />
    void IPreparedPenguin.PrepareMoves(IReadOnlySet<PenguinPosition> occupied, Random random)
    {
        _occupied = occupied;
        random.Shuffle(_directions);
    }

    /// <inheritdoc />
    void IWellbeingPenguin.Settle(IHexMap map, PenguinPosition current, IReadOnlySet<PenguinPosition> occupied, Weather weather)
    {
        _lastScore = FieldScore(map, current, current, occupied, weather);
        _wellbeing += _lastScore;
    }

    private protected override DesiredMoves RankMoves(ISimulationStep start, Weather weather)
    {
        var occupied = _occupied ?? throw new InvalidOperationException("Prepare moves before planning.");
        var map = start.Map;
        var current = start.Positions[Id - 1];
        _stage = PlanningStage.Local;
        var currentScore = FieldScore(map, current, current, occupied, weather);
        if (SustainsWellbeing(currentScore))
        {
            return (current, null, null, null, null, null, null);
        }

        Span<PenguinPosition> freeBuffer = stackalloc PenguinPosition[6];
        var freeNeighbors = CollectFreeNeighbors(map, current, occupied, freeBuffer);
        if (freeNeighbors.IsEmpty)
        {
            return (current, null, null, null, null, null, null);
        }

        Span<PenguinPosition?> choices = stackalloc PenguinPosition?[7];
        choices.Clear();
        var safeCount = RankSustainingNeighbors(map, freeNeighbors, current, occupied, weather, choices);
        if (safeCount > 0)
        {
            choices[safeCount] = current;
            return ToDesiredMoves(choices);
        }

        var context = new ShelterContext(map, start.Positions, current, occupied, weather, currentScore, EdgeStep: null);
        context = context with { EdgeStep = FindEdgeStep(context, freeNeighbors) };
        if (HasExposureContrast(weather) && FindShelterStep(context, freeNeighbors) is { } route)
        {
            _stage = PlanningStage.Shelter;
            return (route.First, current, null, null, null, null, null);
        }

        if (context.EdgeStep is { } edgeStep)
        {
            _stage = PlanningStage.EdgeFollowing;
            return (edgeStep, current, null, null, null, null, null);
        }

        _stage = PlanningStage.Exploring;
        for (var index = 0; index < freeNeighbors.Length; index++)
        {
            choices[index] = freeNeighbors[index];
        }
        choices[freeNeighbors.Length] = current;
        return ToDesiredMoves(choices);
    }

    /// <summary>
    /// Returns the first step and the target when the bird finds shelter worth heading for, or null to fall back to
    /// the edge step or exploration. While gathering, meaning without an edge step, any better target counts,
    /// including cells next to a single bird. In a crowd only targets that keep wellbeing positive count. Targets
    /// that keep wellbeing positive always rank first. <paramref name="freeNeighbors"/> lists the free neighbors in
    /// seeded order.
    /// </summary>
    private (PenguinPosition First, PenguinPosition Target)? FindShelterStep(
        ShelterContext context, ReadOnlySpan<PenguinPosition> freeNeighbors)
    {
        var gathering = context.EdgeStep is null;
        var targets = CollectGroupEdgeTargets(context, includeLoneBirds: gathering);
        var target = SelectTarget(context, targets, (0, context.CurrentScore), (cell, score) =>
        {
            var sustains = SustainsWellbeing(score);
            if (score <= context.CurrentScore || (!gathering && !sustains))
            {
                return null;
            }
            return (sustains ? 1 : 0, score + LeewardBonus(context, cell));
        });
        return ApproachTarget(context, freeNeighbors, target);
    }

    /// <summary>Returns the downwind step along the group edge in a crowd, or null outside a crowd.</summary>
    private PenguinPosition? FindEdgeStep(ShelterContext context, ReadOnlySpan<PenguinPosition> freeNeighbors)
    {
        if (CountNearbyBirds(context, context.Current) < MinimumCrowd)
        {
            return null;
        }
        return FollowGroupEdge(context, freeNeighbors);
    }

    /// <summary>Whether staying on a field with this score for the forecast horizon keeps wellbeing positive.</summary>
    private bool SustainsWellbeing(int score)
    {
        return _wellbeing + (long)hyperparameters.ForecastSteps * score > 0;
    }

    /// <summary>
    /// Scores the free cells within sight that border a visible group, meaning a bird with another bird next to it.
    /// With <paramref name="includeLoneBirds"/> the cells around single birds count as well.
    /// </summary>
    private Dictionary<PenguinPosition, int> CollectGroupEdgeTargets(ShelterContext context, bool includeLoneBirds)
    {
        var capacity = VisibleBirdCapacity(context);
        if (capacity <= MaxStackCells)
        {
            Span<PenguinPosition> buffer = stackalloc PenguinPosition[capacity];
            return CollectGroupEdgeTargets(context, buffer[..CollectVisibleBirds(context, buffer)], includeLoneBirds);
        }

        var rented = ArrayPool<PenguinPosition>.Shared.Rent(capacity);
        try
        {
            var span = rented.AsSpan();
            return CollectGroupEdgeTargets(context, span[..CollectVisibleBirds(context, span)], includeLoneBirds);
        }
        finally
        {
            ArrayPool<PenguinPosition>.Shared.Return(rented);
        }
    }

    /// <summary>
    /// Picks the best-rated target that beats <paramref name="threshold"/>: highest priority, then highest score,
    /// then shortest distance, then lowest coordinates. <paramref name="rate"/> returns null to skip a target.
    /// </summary>
    private static PenguinPosition? SelectTarget(ShelterContext context, Dictionary<PenguinPosition, int> targets,
        (int Priority, int Score) threshold, Func<PenguinPosition, int, (int Priority, int Score)?> rate)
    {
        PenguinPosition? best = null;
        var bestRank = (-threshold.Priority, -threshold.Score, 0, (ushort)0, (ushort)0);
        foreach (var (cell, score) in targets)
        {
            if (rate(cell, score) is not { } rating)
            {
                continue;
            }

            var rank = (-rating.Priority, -rating.Score, context.Map.Distance(context.Current, cell), cell.Q, cell.R);
            if (rank.CompareTo(bestRank) < 0)
            {
                bestRank = rank;
                best = cell;
            }
        }
        return best;
    }

    /// <summary>
    /// Steps to the free neighbor closest to <paramref name="target"/> in straight-line distance, even if that step
    /// is sideways or blocked further on. Equal steps keep the seeded direction order. Returns null without a target.
    /// </summary>
    private static (PenguinPosition First, PenguinPosition Target)? ApproachTarget(ShelterContext context,
        ReadOnlySpan<PenguinPosition> freeNeighbors, PenguinPosition? target)
    {
        if (target is not { } destination)
        {
            return null;
        }

        var first = freeNeighbors[0];
        var closest = context.Map.SquaredEuclideanDistance(first, destination);
        foreach (var neighbor in freeNeighbors[1..])
        {
            var distance = context.Map.SquaredEuclideanDistance(neighbor, destination);
            if (distance < closest)
            {
                closest = distance;
                first = neighbor;
            }
        }
        return (first, destination);
    }

    /// <summary>
    /// Returns the wind weight times the positive balance of birds upwind over birds downwind of <paramref name="target"/>, over
    /// the weighted rings within sight. Without wind or wind weight it is zero.
    /// </summary>
    private int LeewardBonus(ShelterContext context, PenguinPosition target)
    {
        var (map, _, observer, occupied, weather, _, _) = context;
        if (weather.WindSpeedMetersPerSecond <= 0 || hyperparameters.WindWeight == 0)
        {
            return 0;
        }

        var upwindDirection = weather.UpwindDirection;
        var downwindDirection = (upwindDirection + 3) % 6;
        var balance = 0;
        for (ushort distance = 1; distance <= Math.Min(HuddleScoring.Rings, (int)hyperparameters.SightRange); distance++)
        {
            var upwind = map.GetCellInDirection(target, upwindDirection, distance);
            var downwind = map.GetCellInDirection(target, downwindDirection, distance);
            if (upwind is { } windwardBird && windwardBird != observer && occupied.Contains(windwardBird))
            {
                balance += HuddleScoring.Scale / distance;
            }
            if (downwind is { } leewardBird && leewardBird != observer && occupied.Contains(leewardBird))
            {
                balance -= HuddleScoring.Scale / distance;
            }
        }
        return Math.Max(0, balance) * hyperparameters.WindWeight;
    }

    /// <summary>Counts the other birds within <see cref="CrowdRadius"/> of <paramref name="cell"/> that the bird can see.</summary>
    private int CountNearbyBirds(ShelterContext context, PenguinPosition cell)
    {
        var (map, _, observer, occupied, _, _, _) = context;
        Span<PenguinPosition> ring = stackalloc PenguinPosition[6 * CrowdRadius];
        var nearby = 0;
        var radius = Math.Min(CrowdRadius, (int)hyperparameters.SightRange);
        for (ushort distance = 1; distance <= radius; distance++)
        {
            var count = map.GetRing(cell, distance, ring);
            foreach (var neighbor in ring[..count])
            {
                if (neighbor != observer && occupied.Contains(neighbor) && map.Distance(observer, neighbor) <= hyperparameters.SightRange)
                {
                    nearby++;
                }
            }
        }
        return nearby;
    }

    /// <summary>
    /// Returns the free neighbor that moves furthest downwind while it stays next to a neighboring group member,
    /// meaning a bird that touches another bird besides this one. Returns null without wind or such a step.
    /// </summary>
    private static PenguinPosition? FollowGroupEdge(ShelterContext context, ReadOnlySpan<PenguinPosition> freeNeighbors)
    {
        var (map, _, current, occupied, weather, _, _) = context;
        if (weather.WindSpeedMetersPerSecond <= 0)
        {
            return null;
        }

        Span<PenguinPosition> contactBuffer = stackalloc PenguinPosition[6];
        var groupContacts = CollectGroupContacts(map, current, occupied, contactBuffer);
        PenguinPosition? best = null;
        const double projectionTolerance = 1e-9;
        var bestProgress = projectionTolerance;
        foreach (var candidate in freeNeighbors)
        {
            var progress = -map.ProjectAlongBearing(current, candidate, weather.WindDirectionDegrees);
            if (progress <= bestProgress + projectionTolerance)
            {
                continue;
            }
            foreach (var contact in groupContacts)
            {
                if (map.Distance(candidate, contact) == 1)
                {
                    best = candidate;
                    bestProgress = progress;
                    break;
                }
            }
        }
        return best;
    }

    /// <summary>Writes the free neighbors in this step's seeded direction order and returns them.</summary>
    private Span<PenguinPosition> CollectFreeNeighbors(IHexMap map, PenguinPosition current,
        IReadOnlySet<PenguinPosition> occupied, Span<PenguinPosition> buffer)
    {
        var count = 0;
        foreach (var direction in _directions)
        {
            if (map.GetCellInDirection(current, direction, 1) is { } cell && !occupied.Contains(cell))
            {
                buffer[count++] = cell;
            }
        }
        return buffer[..count];
    }

    /// <summary>
    /// Writes the free neighbors whose forecast stays positive, best score first, into <paramref name="choices"/>
    /// and returns their count.
    /// </summary>
    private int RankSustainingNeighbors(IHexMap map, ReadOnlySpan<PenguinPosition> freeNeighbors, PenguinPosition current,
        IReadOnlySet<PenguinPosition> occupied, Weather weather, Span<PenguinPosition?> choices)
    {
        Span<(int NegativeScore, int Index)> sustaining = stackalloc (int, int)[6];
        var count = 0;
        for (var index = 0; index < freeNeighbors.Length; index++)
        {
            var score = FieldScore(map, freeNeighbors[index], current, occupied, weather);
            if (SustainsWellbeing(score))
            {
                sustaining[count++] = (-score, index);
            }
        }

        sustaining[..count].Sort();
        for (var index = 0; index < count; index++)
        {
            choices[index] = freeNeighbors[sustaining[index].Index];
        }
        return count;
    }

    /// <summary>Scores the free cells within sight next to <paramref name="visibleBirds"/>, the other birds within sight.</summary>
    private Dictionary<PenguinPosition, int> CollectGroupEdgeTargets(ShelterContext context,
        ReadOnlySpan<PenguinPosition> visibleBirds, bool includeLoneBirds)
    {
        var (map, _, current, occupied, weather, _, _) = context;
        var targets = new Dictionary<PenguinPosition, int>();
        Span<PenguinPosition> neighbors = stackalloc PenguinPosition[6];
        foreach (var member in visibleBirds)
        {
            var count = map.GetNeighbors(member, neighbors);
            if (!includeLoneBirds && !HasVisibleNeighbor(context, neighbors[..count]))
            {
                continue;
            }

            foreach (var cell in neighbors[..count])
            {
                if (!occupied.Contains(cell) && !targets.ContainsKey(cell) && map.Distance(current, cell) <= hyperparameters.SightRange)
                {
                    targets.Add(cell, FieldScore(map, cell, current, occupied, weather, fromTarget: true));
                }
            }
        }
        return targets;
    }

    /// <summary>
    /// How large a buffer <see cref="CollectVisibleBirds"/> needs: the cells within sight, or the population if that is
    /// smaller.
    /// </summary>
    private int VisibleBirdCapacity(ShelterContext context)
    {
        return (int)Math.Min(context.Map.CountCellsInRadius(hyperparameters.SightRange), context.Positions.Count);
    }

    /// <summary>
    /// Writes the other birds within sight into <paramref name="buffer"/> and returns their count. It walks the cells
    /// within sight when there are fewer of them than birds, and all birds otherwise, so the cost does not grow with
    /// the population. The order differs between the two ways, but callers do not depend on it.
    /// </summary>
    private int CollectVisibleBirds(ShelterContext context, Span<PenguinPosition> buffer)
    {
        var (map, positions, current, occupied, _, _, _) = context;
        var sight = hyperparameters.SightRange;
        var count = 0;
        if (map.CountCellsInRadius(sight) < positions.Count)
        {
            var cellCount = map.GetCellsInRadius(current, sight, buffer);
            foreach (var cell in buffer[..cellCount])
            {
                if (occupied.Contains(cell))
                {
                    buffer[count++] = cell;
                }
            }
            return count;
        }

        foreach (var member in positions)
        {
            if (member != current && map.Distance(current, member) <= sight)
            {
                buffer[count++] = member;
            }
        }
        return count;
    }

    private bool HasExposureContrast(Weather weather)
    {
        // Without a weight that applies, every field has the same exposure.
        return hyperparameters.NeighborWeight != 0 || (hyperparameters.WindWeight != 0 && weather.WindSpeedMetersPerSecond != 0);
    }

    private bool HasVisibleNeighbor(ShelterContext context, ReadOnlySpan<PenguinPosition> neighbors)
    {
        foreach (var neighbor in neighbors)
        {
            if (neighbor != context.Current && context.Occupied.Contains(neighbor) &&
                context.Map.Distance(context.Current, neighbor) <= hyperparameters.SightRange)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Scores a cell over the weighted rings within sight: +w/d for an occupied slot and −w/d for an empty or
    /// off-map one, with w the neighbor weight, plus ± wind weight/d for the upwind slot in wind. Without <paramref name="fromTarget"/> only birds within
    /// sight of <paramref name="observer"/> count.
    /// </summary>
    private int FieldScore(IHexMap map, PenguinPosition cell, PenguinPosition observer,
        IReadOnlySet<PenguinPosition> occupied, Weather weather, bool fromTarget = false)
    {
        var score = EmptyScore(weather);
        var windy = weather.WindSpeedMetersPerSecond > 0;
        Span<PenguinPosition> ring = stackalloc PenguinPosition[6 * HuddleScoring.Rings];
        for (ushort distance = 1; distance <= Math.Min((int)hyperparameters.SightRange, HuddleScoring.Rings); distance++)
        {
            var count = map.GetRing(cell, distance, ring);
            var upwind = windy ? map.GetCellInDirection(cell, weather.UpwindDirection, distance) : null;
            var sum = 0;
            foreach (var neighbor in ring[..count])
            {
                if (neighbor != observer && occupied.Contains(neighbor) &&
                    (fromTarget || map.Distance(observer, neighbor) <= hyperparameters.SightRange))
                {
                    sum += 2 * hyperparameters.NeighborWeight;
                    if (neighbor == upwind)
                    {
                        sum += 2 * hyperparameters.WindWeight;
                    }
                }
            }
            score += sum * (HuddleScoring.Scale / distance);
        }
        return score;
    }

    /// <summary>The score of a cell with no bird in any scored ring, the starting point of <see cref="FieldScore"/>.</summary>
    private int EmptyScore(Weather weather)
    {
        var emptyScore = 0;
        var depth = Math.Min((int)hyperparameters.SightRange, HuddleScoring.Rings);
        var windy = weather.WindSpeedMetersPerSecond > 0;
        for (var distance = 1; distance <= depth; distance++)
        {
            emptyScore -= (6 * distance * hyperparameters.NeighborWeight + (windy ? hyperparameters.WindWeight : 0)) *
                (HuddleScoring.Scale / distance);
        }
        return emptyScore;
    }

    private static Span<PenguinPosition> CollectGroupContacts(IHexMap map, PenguinPosition current,
        IReadOnlySet<PenguinPosition> occupied, Span<PenguinPosition> buffer)
    {
        Span<PenguinPosition> neighbors = stackalloc PenguinPosition[6];
        Span<PenguinPosition> memberNeighbors = stackalloc PenguinPosition[6];
        var count = map.GetNeighbors(current, neighbors);
        var contactCount = 0;
        foreach (var member in neighbors[..count])
        {
            if (!occupied.Contains(member))
            {
                continue;
            }

            var memberCount = map.GetNeighbors(member, memberNeighbors);
            foreach (var other in memberNeighbors[..memberCount])
            {
                if (other != current && occupied.Contains(other))
                {
                    buffer[contactCount++] = member;
                    break;
                }
            }
        }
        return buffer[..contactCount];
    }

    private static DesiredMoves ToDesiredMoves(ReadOnlySpan<PenguinPosition?> choices)
    {
        return (choices[0], choices[1], choices[2], choices[3], choices[4], choices[5], choices[6]);
    }
}
