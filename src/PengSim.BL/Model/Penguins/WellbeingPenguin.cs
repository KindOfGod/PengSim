using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>Compares local wellbeing forecasts and seeks reachable shelter when cooling persists.</summary>
internal sealed class WellbeingPenguin(ushort id, HuddleSettings settings, PenguinKind kind = PenguinKind.MinimalHuddle) : Penguin(id), IWellbeingPenguin
{
    private const int Rings = 5;
    private const int DensityRadius = 3;
    private const int EdgeDensityRadius = 2;
    private const int MinimumEdgeNeighbors = 8;
    private const int Scale = 60;
    private static readonly IReadOnlyList<string> Columns = Array.AsReadOnly(new[]
        { "wellbeing", "field_score", "planning_stage" });
    private readonly int[] _directions = [0, 1, 2, 3, 4, 5];
    private readonly Dictionary<PenguinPosition, int> _candidateScores = new();
    private IReadOnlySet<PenguinPosition>? _occupied;
    private PenguinPosition? _target;
    private long _wellbeing;
    private int _lastScore;
    private int _stage;

    public override IReadOnlyList<string> StateColumns => Columns;

    public override void WriteState(Span<double> values)
    {
        values[0] = (double)_wellbeing / Scale;
        values[1] = (double)_lastScore / Scale;
        values[2] = _stage;
    }

    void IPreparedPenguin.PrepareMoves(IReadOnlySet<PenguinPosition> occupied, Random random)
    {
        _occupied = occupied;
        random.Shuffle(_directions);
    }

    void IWellbeingPenguin.Settle(IHexMap map, PenguinPosition current, IReadOnlySet<PenguinPosition> occupied, Weather weather)
    {
        _lastScore = FieldScore(map, current, current, occupied, weather);
        _wellbeing += _lastScore;
    }

    private protected override DesiredMoves RankMoves(ISimulationStep start, Weather weather)
    {
        var occupied = _occupied ?? throw new InvalidOperationException("Prepare moves before planning.");
        var current = start.Positions[Id - 1];
        var previousTarget = _target;
        _target = null;
        _stage = 1;
        var local = FieldScore(start.Map, current, current, occupied, weather);
        if (SustainsWellbeing(local))
        {
            return (current, null, null, null, null, null, null);
        }
        Span<PenguinPosition> options = stackalloc PenguinPosition[7];
        options[0] = current;
        var count = 1;
        foreach (var direction in _directions)
        {
            if (start.Map.GetCellInDirection(current, direction, 1) is { } cell && !occupied.Contains(cell))
            {
                options[count++] = cell;
            }
        }
        options = options[..count];
        if (count == 1)
        {
            return (current, null, null, null, null, null, null);
        }

        Span<PenguinPosition?> choices = stackalloc PenguinPosition?[7];
        choices.Clear();
        var bestLocal = local;
        Span<(int NegativeScore, int Index)> safe = stackalloc (int, int)[6];
        var safeCount = 0;
        for (var index = 1; index < count; index++)
        {
            var score = FieldScore(start.Map, options[index], current, occupied, weather);
            bestLocal = Math.Max(bestLocal, score);
            if (SustainsWellbeing(score))
            {
                safe[safeCount++] = (-score, index);
            }
        }
        PenguinPosition? edgeStep = null;
        if (safeCount == 0 && kind == PenguinKind.DenseEdgeHuddle &&
            CountNearbyBirds(start.Map, current, current, occupied, EdgeDensityRadius) >= MinimumEdgeNeighbors)
        {
            edgeStep = FollowGroupEdge(start.Map, options, occupied, weather);
        }
        if (safeCount > 0)
        {
            safe[..safeCount].Sort();
            for (var index = 0; index < safeCount; index++)
            {
                choices[index] = options[safe[index].Index];
            }
            choices[safeCount] = current;
        }
        else if (FindShelterStep(start, options, occupied, weather, bestLocal, local, previousTarget,
                     allowIncremental: kind == PenguinKind.DenseEdgeHuddle && edgeStep is null) is { } route)
        {
            _stage = 2;
            if (kind is PenguinKind.PersistentHuddle or PenguinKind.DirectHuddle)
            {
                _target = route.Target;
            }
            choices[0] = route.First;
            choices[1] = current;
        }
        else if ((kind == PenguinKind.WindFollowingHuddle
            ? FollowGroupEdge(start.Map, options, occupied, weather)
            : edgeStep) is { } downwindStep)
        {
            _stage = 3;
            choices[0] = downwindStep;
            choices[1] = current;
        }
        else
        {
            _stage = kind is PenguinKind.WindFollowingHuddle or PenguinKind.DenseEdgeHuddle ? 4 : 3;
            for (var index = 1; index < count; index++)
            {
                choices[index - 1] = options[index];
            }
            choices[count - 1] = current;
        }
        return (choices[0], choices[1], choices[2], choices[3], choices[4], choices[5], choices[6]);
    }

    private bool SustainsWellbeing(int score)
    {
        return _wellbeing + (long)settings.ForecastSteps * score > 0;
    }

    private int FieldScore(IHexMap map, PenguinPosition cell, PenguinPosition observer,
        IReadOnlySet<PenguinPosition> occupied, Weather weather, bool evaluateFromTarget = false)
    {
        var score = EmptyScore(weather);
        var windy = weather.WindSpeedMetersPerSecond > 0;
        Span<PenguinPosition> ring = stackalloc PenguinPosition[6 * Rings];
        for (ushort distance = 1; distance <= Math.Min((int)settings.SightRange, Rings); distance++)
        {
            var count = map.GetRing(cell, distance, ring);
            var upwind = windy ? map.GetCellInDirection(cell, weather.UpwindDirection, distance) : null;
            // Each missing position (including beyond an edge) represents exposure.
            var sum = 0;
            foreach (var neighbor in ring[..count])
            {
                if (neighbor != observer && occupied.Contains(neighbor) &&
                    (evaluateFromTarget || map.Distance(observer, neighbor) <= settings.SightRange))
                {
                    sum += 2 * settings.NeighborWeight;
                    if (neighbor == upwind)
                    {
                        sum += 2 * settings.WindWeight;
                    }
                }
            }
            score += sum * (Scale / distance);
        }
        return score;
    }

    private (PenguinPosition First, PenguinPosition Target)? FindShelterStep(ISimulationStep start, ReadOnlySpan<PenguinPosition> options,
        IReadOnlySet<PenguinPosition> occupied, Weather weather, int bestLocal, int currentScore, PenguinPosition? previousTarget, bool allowIncremental)
    {
        var current = options[0];
        // Without another visible bird all fields have the same exposure.
        if (settings.NeighborWeight == 0 &&
            (settings.WindWeight == 0 || weather.WindSpeedMetersPerSecond == 0))
        {
            return null;
        }
        var targets = _candidateScores;
        targets.Clear();
        Span<PenguinPosition> neighbors = stackalloc PenguinPosition[6];
        foreach (var member in start.Positions)
        {
            if (member == current || start.Map.Distance(current, member) > settings.SightRange)
            {
                continue;
            }
            var count = start.Map.GetNeighbors(member, neighbors);
            var grouped = false;
            foreach (var neighbor in neighbors[..count])
            {
                if (neighbor != current && occupied.Contains(neighbor) && start.Map.Distance(current, neighbor) <= settings.SightRange)
                {
                    grouped = true;
                    break;
                }
            }
            if (!grouped && !allowIncremental)
            {
                continue;
            }
            foreach (var cell in neighbors[..count])
            {
                if (!occupied.Contains(cell) && !targets.ContainsKey(cell) && start.Map.Distance(current, cell) <= settings.SightRange)
                {
                    // Evaluate the shelter the bird would have after arriving at this candidate.
                    targets.Add(cell, FieldScore(start.Map, cell, current, occupied, weather,
                        evaluateFromTarget: kind is PenguinKind.ShelterHuddle or PenguinKind.LeewardHuddle or PenguinKind.WindFollowingHuddle or PenguinKind.DenseEdgeHuddle));
                }
            }
        }
        if (kind is PenguinKind.DirectHuddle or PenguinKind.ReevaluatingHuddle or PenguinKind.DensityHuddle or PenguinKind.ShelterHuddle or PenguinKind.LeewardHuddle or PenguinKind.WindFollowingHuddle or PenguinKind.DenseEdgeHuddle)
        {
            return ApproachVisibleTarget(start.Map, options, targets, currentScore, previousTarget, occupied, weather, allowIncremental);
        }
        if (previousTarget is { } target && targets.TryGetValue(target, out var score) && score > currentScore)
        {
            var retained = FirstStepToShelter(start.Map, options, occupied, targets, currentScore, target);
            if (retained.HasValue)
            {
                return retained;
            }
        }
        if (!targets.Values.Any(score => score > bestLocal))
        {
            return null;
        }
        return FirstStepToShelter(start.Map, options, occupied, targets, bestLocal);
    }

    private (PenguinPosition First, PenguinPosition Target)? ApproachVisibleTarget(IHexMap map,
        ReadOnlySpan<PenguinPosition> options, Dictionary<PenguinPosition, int> targets, int currentScore,
        PenguinPosition? previousTarget, IReadOnlySet<PenguinPosition> occupied, Weather weather, bool allowIncremental)
    {
        var current = options[0];
        var target = previousTarget;
        if (target is not { } previous || !targets.TryGetValue(previous, out var previousScore) || previousScore <= currentScore)
        {
            target = null;
            var prioritizeDensity = kind == PenguinKind.DensityHuddle;
            var currentDensity = prioritizeDensity ? CountNearbyBirds(map, current, current, occupied) : 0;
            var preferRecovery = kind == PenguinKind.DenseEdgeHuddle;
            var best = (RecoveryPriority: 1, NegativeDensity: -currentDensity, NegativeScore: -currentScore, Distance: 0, Q: (ushort)0, R: (ushort)0);
            foreach (var (cell, score) in targets)
            {
                var density = prioritizeDensity ? CountNearbyBirds(map, cell, current, occupied) : 0;
                var recovers = SustainsWellbeing(score);
                var targetScore = score;
                if (kind is PenguinKind.LeewardHuddle or PenguinKind.WindFollowingHuddle or PenguinKind.DenseEdgeHuddle)
                {
                    if (score <= currentScore || (!allowIncremental && !recovers &&
                        kind is PenguinKind.WindFollowingHuddle or PenguinKind.DenseEdgeHuddle))
                    {
                        continue;
                    }
                    targetScore += LeewardBonus(map, cell, current, occupied, weather);
                }
                var rank = (preferRecovery && recovers ? 0 : 1, -density, -targetScore, map.Distance(current, cell), cell.Q, cell.R);
                if (rank.CompareTo(best) < 0)
                {
                    best = rank;
                    target = cell;
                }
            }
        }
        if (target is not { } destination)
        {
            return null;
        }

        // All options after the current cell are free neighbors in seeded tie order.
        var first = options[1];
        var closest = map.SquaredEuclideanDistance(first, destination);
        foreach (var neighbor in options[2..])
        {
            var distance = map.SquaredEuclideanDistance(neighbor, destination);
            if (distance < closest)
            {
                closest = distance;
                first = neighbor;
            }
        }
        return (first, destination);
    }

    private static PenguinPosition? FollowGroupEdge(IHexMap map, ReadOnlySpan<PenguinPosition> options,
        IReadOnlySet<PenguinPosition> occupied, Weather weather)
    {
        if (weather.WindSpeedMetersPerSecond <= 0)
        {
            return null;
        }

        var current = options[0];
        Span<PenguinPosition> neighbors = stackalloc PenguinPosition[6];
        var count = map.GetNeighbors(current, neighbors);
        Span<PenguinPosition> groupContacts = stackalloc PenguinPosition[6];
        var contactCount = 0;
        Span<PenguinPosition> memberNeighbors = stackalloc PenguinPosition[6];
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
                    groupContacts[contactCount++] = member;
                    break;
                }
            }
        }

        PenguinPosition? best = null;
        const double projectionTolerance = 1e-9;
        var bestProgress = projectionTolerance;
        foreach (var candidate in options[1..])
        {
            var progress = -map.ProjectAlongBearing(current, candidate, weather.WindDirectionDegrees);
            if (progress <= bestProgress + projectionTolerance)
            {
                continue;
            }
            foreach (var contact in groupContacts[..contactCount])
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

    private int LeewardBonus(IHexMap map, PenguinPosition target, PenguinPosition observer,
        IReadOnlySet<PenguinPosition> occupied, Weather weather)
    {
        if (weather.WindSpeedMetersPerSecond <= 0 || settings.WindWeight == 0)
        {
            return 0;
        }

        var upwindDirection = weather.UpwindDirection;
        var downwindDirection = (upwindDirection + 3) % 6;
        var balance = 0;
        for (ushort distance = 1; distance <= Math.Min(Rings, (int)settings.SightRange); distance++)
        {
            var upwind = map.GetCellInDirection(target, upwindDirection, distance);
            var downwind = map.GetCellInDirection(target, downwindDirection, distance);
            if (upwind is { } windwardBird && windwardBird != observer && occupied.Contains(windwardBird))
            {
                balance += Scale / distance;
            }
            if (downwind is { } leewardBird && leewardBird != observer && occupied.Contains(leewardBird))
            {
                balance -= Scale / distance;
            }
        }
        return Math.Max(0, balance) * settings.WindWeight;
    }

    private int CountNearbyBirds(IHexMap map, PenguinPosition cell, PenguinPosition observer,
        IReadOnlySet<PenguinPosition> occupied, int maximumRadius = DensityRadius)
    {
        Span<PenguinPosition> ring = stackalloc PenguinPosition[6 * DensityRadius];
        var nearby = 0;
        var radius = Math.Min(maximumRadius, (int)settings.SightRange);
        for (ushort distance = 1; distance <= radius; distance++)
        {
            var count = map.GetRing(cell, distance, ring);
            foreach (var neighbor in ring[..count])
            {
                if (neighbor != observer && occupied.Contains(neighbor) && map.Distance(observer, neighbor) <= settings.SightRange)
                {
                    nearby++;
                }
            }
        }
        return nearby;
    }

    private int EmptyScore(Weather weather)
    {
        var emptyScore = 0;
        var depth = Math.Min((int)settings.SightRange, Rings);
        var windy = weather.WindSpeedMetersPerSecond > 0;
        for (var distance = 1; distance <= depth; distance++)
        {
            emptyScore -= (6 * distance * settings.NeighborWeight + (windy ? settings.WindWeight : 0)) * (Scale / distance);
        }

        return emptyScore;
    }

    private (PenguinPosition First, PenguinPosition Target)? FirstStepToShelter(IHexMap map, ReadOnlySpan<PenguinPosition> options,
        IReadOnlySet<PenguinPosition> occupied, Dictionary<PenguinPosition, int> targets, int bestLocal, PenguinPosition? onlyTarget = null)
    {
        var recoveryPossible = targets.Values.Any(SustainsWellbeing);
        var visited = new HashSet<PenguinPosition> { options[0] };
        var queue = new Queue<(PenguinPosition Cell, PenguinPosition First, int Distance)>();
        (PenguinPosition First, PenguinPosition Target)? betterStep = null;
        foreach (var first in options[1..])
        {
            visited.Add(first);
            queue.Enqueue((first, first, 1));
        }
        Span<PenguinPosition> neighbors = stackalloc PenguinPosition[6];
        while (queue.TryDequeue(out var path))
        {
            if (path.Cell == onlyTarget)
            {
                return (path.First, path.Cell);
            }
            if (onlyTarget is null && targets.TryGetValue(path.Cell, out var score) && score > bestLocal)
            {
                betterStep ??= (path.First, path.Cell);
                if (!recoveryPossible || SustainsWellbeing(score))
                {
                    return (path.First, path.Cell);
                }
            }
            if (path.Distance >= settings.SightRange)
            {
                continue;
            }
            var count = map.GetNeighbors(path.Cell, neighbors);
            foreach (var next in neighbors[..count])
            {
                if (occupied.Contains(next) || !visited.Add(next))
                {
                    continue;
                }
                queue.Enqueue((next, path.First, path.Distance + 1));
            }
        }
        return betterStep;
    }
}
