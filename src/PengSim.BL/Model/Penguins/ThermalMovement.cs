using System.Numerics;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>Local candidate generation, sensing and deterministic/replayable movement choices.</summary>
internal static class ThermalMovement
{
    internal readonly record struct Option(PenguinPosition Position, int Direction, bool Available,
        ThermalSite Site, bool Affordable, bool Survives, double CoreError, double EnergyJoules)
    {
        internal int CompareCost(Option other)
        {
            var result = other.Affordable.CompareTo(Affordable);
            if (result == 0)
            {
                result = other.Survives.CompareTo(Survives);
            }
            if (result == 0)
            {
                result = CoreError.CompareTo(other.CoreError);
            }
            if (result == 0)
            {
                result = EnergyJoules.CompareTo(other.EnergyJoules);
            }
            return result;
        }
    }

    internal static int Evaluate(IHexMap map, PenguinPosition current, IReadOnlySet<PenguinPosition> occupied,
        Weather weather, BodyState body, int horizon, Span<Option> options)
    {
        var upwind = ThermalDirections.Upwind(weather.WindDirectionDegrees);
        Span<PenguinPosition> cells = stackalloc PenguinPosition[7];
        cells[0] = current;
        var count = 1 + map.GetNeighbors(current, cells[1..]);
        // Staying is option zero. Occupied destinations are also rated, so a blocked best direction is visible.
        for (var index = 0; index < count; index++)
        {
            var position = cells[index];
            var direction = index == 0 ? -1 : ThermalDirections.Toward(current, position);
            var site = Sense(map, position, current, occupied, weather, upwind, out _);
            var moves = position != current;
            var forecast = ThermalBalance.Forecast(body, site, moves, horizon);
            options[index] = new Option(position, direction, !moves || !occupied.Contains(position),
                site, forecast.IsAffordable, forecast.SurvivedHorizon, forecast.CoreError, forecast.EnergyJoules);
        }
        return count;
    }

    internal static ThermalSite Sense(IHexMap map, PenguinPosition position, PenguinPosition self,
        IReadOnlySet<PenguinPosition> occupied, Weather weather, int upwind, out int neighborMask)
    {
        neighborMask = 0;
        Span<PenguinPosition> cells = stackalloc PenguinPosition[6];
        var neighborCount = map.GetNeighbors(position, cells);
        foreach (var neighbor in cells[..neighborCount])
        {
            if (neighbor != self && occupied.Contains(neighbor))
            {
                neighborMask |= 1 << ThermalDirections.Toward(position, neighbor);
            }
        }
        var count = BitOperations.PopCount((uint)neighborMask);
        return ThermalBalance.Site(weather, count, (neighborMask & (1 << upwind)) != 0);
    }

    internal static int Select(ReadOnlySpan<Option> options, IHexMap map, IReadOnlySet<PenguinPosition> occupied,
        int radius, bool explore, Random random, out int rule)
    {
        rule = 1;
        Span<int> free = stackalloc int[6];
        var freeCount = 0;
        for (var index = 1; index < options.Length; index++)
        {
            if (options[index].Available && options[index].Affordable &&
                (!options[0].Survives || options[index].Survives))
            {
                free[freeCount++] = index;
            }
        }
        if (freeCount == 0)
        {
            return 0;
        }
        free = free[..freeCount];
        if (explore)
        {
            rule = 4;
            return Draw(free, random);
        }

        if (LocallyUniform(options))
        {
            var heading = CrowdDirection(map, options[0].Position, occupied, radius, random);
            if (heading >= 0)
            {
                rule = 3;
                return NearestFree(options, free, heading, random);
            }
        }

        var ideal = BestOption(options, random);
        if (options[ideal].Available)
        {
            return ideal;
        }
        rule = 2;
        return NearestFree(options, free, options[ideal].Direction, random);
    }

    private static bool LocallyUniform(ReadOnlySpan<Option> options)
    {
        // Compare site conditions before charging walking. Identical exposed cells would otherwise never tie with staying.
        foreach (var option in options[1..])
        {
            if (option.Site != options[0].Site)
            {
                return false;
            }
        }
        return true;
    }

    private static int BestOption(ReadOnlySpan<Option> options, Random random)
    {
        Span<int> ties = stackalloc int[7];
        var count = 1;
        ties[0] = 0;
        for (var index = 1; index < options.Length; index++)
        {
            var best = options[ties[0]];
            var comparison = options[index].CompareCost(best);
            if (comparison == 0)
            {
                // Standing wins exact ties. Otherwise use a free equally good target ahead of a blocked one.
                if (ties[0] == 0)
                {
                    continue;
                }
                comparison = best.Available.CompareTo(options[index].Available);
            }
            if (comparison < 0)
            {
                count = 0;
            }
            if (comparison <= 0)
            {
                ties[count++] = index;
            }
        }
        return Draw(ties[..count], random);
    }

    private static int CrowdDirection(IHexMap map, PenguinPosition current, IReadOnlySet<PenguinPosition> occupied,
        int radius, Random random)
    {
        if (radius == 0 || occupied.Count < 2)
        {
            return -1;
        }
        Span<int> counts = stackalloc int[6];
        counts.Clear();
        foreach (var position in occupied)
        {
            if (position != current && map.Distance(current, position) <= radius)
            {
                counts[ThermalDirections.Toward(current, position)]++;
            }
        }
        var most = 0;
        var count = 0;
        Span<int> directions = stackalloc int[6];
        for (var direction = 0; direction < counts.Length; direction++)
        {
            if (counts[direction] == 0 || counts[direction] < most)
            {
                continue;
            }
            if (counts[direction] > most)
            {
                most = counts[direction];
                count = 0;
            }
            directions[count++] = direction;
        }
        return count == 0 ? -1 : Draw(directions[..count], random);
    }

    private static int NearestFree(ReadOnlySpan<Option> options, ReadOnlySpan<int> free, int heading, Random random)
    {
        Span<int> ties = stackalloc int[6];
        var count = 0;
        var bestAngle = 7;
        foreach (var index in free)
        {
            var difference = Math.Abs(options[index].Direction - heading);
            var angle = Math.Min(difference, 6 - difference);
            var comparison = angle.CompareTo(bestAngle);
            if (comparison == 0)
            {
                comparison = options[index].CompareCost(options[ties[0]]);
            }
            if (comparison < 0)
            {
                bestAngle = angle;
                count = 0;
            }
            if (comparison <= 0)
            {
                ties[count++] = index;
            }
        }
        return Draw(ties[..count], random);
    }

    private static int Draw(ReadOnlySpan<int> choices, Random random)
    {
        return choices.Length == 1 ? choices[0] : choices[random.Next(choices.Length)];
    }
}
