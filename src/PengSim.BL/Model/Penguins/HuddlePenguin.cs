using System.Collections.Concurrent;
using System.Buffers;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>
/// Kind 1, the huddle rule. A bird accumulates wellbeing from the shelter of its field, capped on both sides so that
/// a long comfortable or cold spell does not delay its reaction to new weather. It stays, or steps to a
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

    /// <summary>The wellbeing cap, in steps on the best sheltered field.</summary>
    private const int WellbeingCapFields = 1;
    private static readonly IReadOnlyList<string> Columns =
        Array.AsReadOnly(new[] { "wellbeing", "field_score", "planning_stage" });
    private readonly int[] _directions = [0, 1, 2, 3, 4, 5];
    private readonly Dictionary<PenguinPosition, long> _candidateScores = new();
    private IReadOnlySet<PenguinPosition>? _occupied;
    private ConcurrentDictionary<PenguinPosition, long>? _targetScores;
    private readonly long _wellbeingCap = WellbeingCapFields * HuddleScoring.ShelteredScore(hyperparameters);
    private long _wellbeing;
    private long _lastScore;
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
    void IPreparedPenguin.PrepareMoves(IReadOnlySet<PenguinPosition> occupied, Random random,
        ConcurrentDictionary<PenguinPosition, long> targetScores)
    {
        _occupied = occupied;
        _targetScores = targetScores;
        random.Shuffle(_directions);
    }

    /// <inheritdoc />
    void IWellbeingPenguin.Settle(IHexMap map, PenguinPosition current, IReadOnlySet<PenguinPosition> occupied, Weather weather)
    {
        _lastScore = HuddleScoring.FieldScore(hyperparameters, map, current, current, occupied, weather);
        _wellbeing = Math.Clamp(_wellbeing + _lastScore, -_wellbeingCap, _wellbeingCap);
    }

    private protected override DesiredMoves RankMoves(ISimulationStep start, Weather weather)
    {
        var occupied = _occupied ?? throw new InvalidOperationException("Prepare moves before planning.");
        var map = start.Map;
        var current = start.Positions[Id - 1];
        _stage = PlanningStage.Local;
        var currentScore = HuddleScoring.FieldScore(hyperparameters, map, current, current, occupied, weather);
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

        var context = new ShelterContext(map, start.Positions, current, occupied, weather, currentScore);
        var edgeStep = FindEdgeStep(context, freeNeighbors);
        if (HasExposureContrast(weather) && FindShelterStep(context, freeNeighbors, edgeStep is null) is { } step)
        {
            _stage = PlanningStage.Shelter;
            return (step, current, null, null, null, null, null);
        }

        if (edgeStep.HasValue)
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

    private PenguinPosition? FindShelterStep(ShelterContext context, ReadOnlySpan<PenguinPosition> freeNeighbors,
        bool gathering)
    {
        var targets = CollectGroupEdgeTargets(context, includeLoneBirds: gathering);
        var target = SelectTarget(context, targets, gathering);
        return target is { } destination ? ApproachTarget(context.Map, freeNeighbors, destination) : null;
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
    private bool SustainsWellbeing(long score)
    {
        return _wellbeing + (long)hyperparameters.ForecastSteps * score > 0;
    }

    /// <summary>
    /// Scores the free cells within sight that border a visible group, meaning a bird with another bird next to it.
    /// With <paramref name="includeLoneBirds"/> the cells around single birds count as well.
    /// </summary>
    private Dictionary<PenguinPosition, long> CollectGroupEdgeTargets(ShelterContext context, bool includeLoneBirds)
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

    /// <summary>Prefer recovery, then leeward shelter, distance and finally coordinates for deterministic ties.</summary>
    private PenguinPosition? SelectTarget(ShelterContext context, Dictionary<PenguinPosition, long> targets, bool gathering)
    {
        PenguinPosition? best = null;
        var bestRank = (1, -context.CurrentScore, 0, (ushort)0, (ushort)0);
        foreach (var (cell, score) in targets)
        {
            var sustains = SustainsWellbeing(score);
            if (score <= context.CurrentScore || (!gathering && !sustains))
            {
                continue;
            }

            var rating = score + LeewardBonus(context, cell);
            var rank = (sustains ? 0 : 1, -rating, context.Map.Distance(context.Current, cell), cell.Q, cell.R);
            if (rank.CompareTo(bestRank) < 0)
            {
                bestRank = rank;
                best = cell;
            }
        }
        return best;
    }

    /// <summary>Take the closest free step, keeping seeded direction order for ties.</summary>
    private static PenguinPosition ApproachTarget(IHexMap map, ReadOnlySpan<PenguinPosition> freeNeighbors,
        PenguinPosition destination)
    {
        var first = freeNeighbors[0];
        var closest = map.SquaredEuclideanDistance(first, destination);
        foreach (var neighbor in freeNeighbors[1..])
        {
            var distance = map.SquaredEuclideanDistance(neighbor, destination);
            if (distance < closest)
            {
                closest = distance;
                first = neighbor;
            }
        }
        return first;
    }

    /// <summary>
    /// Returns the wind weight times the positive balance of birds upwind over birds downwind of <paramref name="target"/>, over
    /// the weighted rings within sight. Without wind or wind weight it is zero.
    /// </summary>
    private long LeewardBonus(ShelterContext context, PenguinPosition target)
    {
        var (map, _, observer, occupied, weather, _) = context;
        if (weather.FeltWindHundredths == 0 || hyperparameters.WindWeight == 0)
        {
            return 0;
        }

        var upwindDirection = weather.UpwindDirection;
        var downwindDirection = (upwindDirection + 3) % 6;
        var balance = 0L;
        for (ushort distance = 1; distance <= Math.Min(HuddleScoring.Rings, (int)hyperparameters.SightRange); distance++)
        {
            var upwind = map.GetRingTriplet(target, upwindDirection, distance);
            var downwind = map.GetRingTriplet(target, downwindDirection, distance);
            balance += (Cover(upwind) - Cover(downwind)) * (HuddleScoring.Scale / (HuddleScoring.FrontParts * distance));
        }
        return Math.Max(0, balance) * hyperparameters.WindWeight;

        int Cover((PenguinPosition? Front, PenguinPosition? Left, PenguinPosition? Right) cells)
        {
            return HuddleScoring.FrontParts * Present(cells.Front) + Present(cells.Left) + Present(cells.Right);
        }

        int Present(PenguinPosition? cell)
        {
            return cell is { } bird && bird != observer && occupied.Contains(bird) ? 1 : 0;
        }
    }

    /// <summary>Counts the other birds within <see cref="CrowdRadius"/> of <paramref name="cell"/> that the bird can see.</summary>
    private int CountNearbyBirds(ShelterContext context, PenguinPosition cell)
    {
        var (map, _, observer, occupied, _, _) = context;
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
        var (map, _, current, occupied, weather, _) = context;
        if (weather.FeltWindHundredths == 0)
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
        Span<(long NegativeScore, int Index)> sustaining = stackalloc (long, int)[6];
        var count = 0;
        for (var index = 0; index < freeNeighbors.Length; index++)
        {
            var score = HuddleScoring.FieldScore(hyperparameters, map, freeNeighbors[index], current, occupied, weather);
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
    private Dictionary<PenguinPosition, long> CollectGroupEdgeTargets(ShelterContext context,
        ReadOnlySpan<PenguinPosition> visibleBirds, bool includeLoneBirds)
    {
        var (map, _, current, occupied, _, _) = context;
        var scores = _targetScores ?? throw new InvalidOperationException("Prepare moves before planning.");
        var targets = _candidateScores;
        targets.Clear();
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
                    targets.Add(cell, HuddleScoring.TargetScore(hyperparameters, context, cell, scores));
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
        var (map, positions, current, occupied, _, _) = context;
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
        return hyperparameters.NeighborWeight != 0 || (hyperparameters.WindWeight != 0 && weather.FeltWindHundredths != 0);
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
