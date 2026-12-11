using System.Numerics;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;
using ThermalCost = (bool Unaffordable, bool Exhausted, double CoreError, double EnergyJoules);

namespace PengSim.BL.Model.Penguins;

/// <summary>Ranks a single hex step using the agent's heat budget, perceived group and recent history.</summary>
internal static class ThermalMovement
{
    private const int HorizonMinutes = 5;
    private const int SearchRadius = 30;
    private const int SparseNeighborLimit = 2;

    private readonly record struct Option(PenguinPosition Position, int Direction, int TieOrder,
        bool Vacant, ThermalCost Cost);

    internal static DesiredMoves Rank(IHexMap map, PenguinPosition current,
        IReadOnlySet<PenguinPosition> occupied, Weather weather, BodyState body, bool explore,
        int[] directionOrder, out int rule, ThermalRuleSettings settings)
    {
        var upwind = ThermalDirections.Upwind(weather.WindDirectionDegrees);
        var site = Sense(map, current, current, occupied, weather, upwind, out _, settings);
        var stay = Cost(body, site, false);
        Span<PenguinPosition> neighbors = stackalloc PenguinPosition[6];
        var neighborCount = map.GetNeighbors(current, neighbors);
        Span<Option> options = stackalloc Option[6];
        var count = 0;
        var uniform = true;
        for (var index = 0; index < neighborCount; index++)
        {
            var position = neighbors[index];
            var nextSite = Sense(map, position, current, occupied, weather, upwind, out _, settings);
            uniform &= nextSite == site;
            var cost = Cost(body, nextSite, true);
            if (!cost.Unaffordable && (stay.Exhausted || !cost.Exhausted))
            {
                var direction = ThermalDirections.Toward(current, position);
                options[count++] = new Option(position, direction, Array.IndexOf(directionOrder, direction),
                    !occupied.Contains(position), cost);
            }
        }

        options = options[..count];
        rule = 1;
        if (options.IsEmpty)
        {
            return (current, null, null, null, null, null, null);
        }

        var (action, heading) = SelectRule(settings.Order, options, stay, explore, site, uniform,
            body, weather, map, current, occupied, directionOrder);
        if (action == 0)
        {
            return (current, null, null, null, null, null, null);
        }
        rule = action;

        // The resolver can still accept an occupied target if its occupant leaves first.
        // After the ideal, try angular detours. For an exploratory step, try the shuffled directions.
        options.Sort(new DirectionComparer(heading));

        Span<PenguinPosition?> choices = stackalloc PenguinPosition?[7];
        choices.Clear();
        var choiceCount = 0;
        foreach (var option in options)
        {
            // A blocked FF1 energy move may only fall back to another strictly improving place.
            if (rule == 1 && option.Cost.CompareTo(stay) >= 0)
            {
                continue;
            }
            choices[choiceCount++] = option.Position;
        }
        choices[choiceCount] = current;
        return (choices[0], choices[1], choices[2], choices[3], choices[4], choices[5], choices[6]);
    }

    internal static ThermalSite Sense(IHexMap map, PenguinPosition position, PenguinPosition self,
        IReadOnlySet<PenguinPosition> occupied, Weather weather, int upwind, out int neighborMask,
        ThermalRuleSettings settings)
    {
        neighborMask = 0;
        Span<PenguinPosition> cells = stackalloc PenguinPosition[6];
        var count = map.GetNeighbors(position, cells);
        foreach (var neighbor in cells[..count])
        {
            if (neighbor != self && occupied.Contains(neighbor))
            {
                neighborMask |= 1 << ThermalDirections.Toward(position, neighbor);
            }
        }
        var neighbors = BitOperations.PopCount((uint)neighborMask);
        var windLaw = settings.Wind;
        var upwindDistance = (neighborMask & (1 << upwind)) != 0 ? 1 : 0;
        if (upwindDistance == 0 && windLaw != ThermalWindLaw.Direct)
        {
            for (ushort distance = 2; distance <= 4; distance++)
            {
                var cell = map.GetCellInDirection(position, upwind, distance);
                if (cell is { } location && location != self && occupied.Contains(location))
                {
                    upwindDistance = distance;
                    break;
                }
            }
        }
        return ThermalBalance.Site(weather, neighbors, upwindDistance, windLaw, settings.Heat);
    }

    private static (int Rule, int Heading) SelectRule(string order, ReadOnlySpan<Option> options,
        ThermalCost stay, bool explore, ThermalSite site, bool uniform, BodyState body, Weather weather,
        IHexMap map, PenguinPosition current, IReadOnlySet<PenguinPosition> occupied, int[] directionOrder)
    {
        foreach (var rule in order)
        {
            if (rule == 'Z' && explore)
            {
                return (4, -1);
            }
            if (rule == 'S' && (site.NeighborCount <= SparseNeighborLimit || uniform) && occupied.Count > 1)
            {
                // Every microclimate variant has the same fully enclosed, directly sheltered endpoint.
                var fullShelter = ThermalBalance.Site(weather, 6, true);
                if (Cost(body, fullShelter, true).CompareTo(stay) < 0)
                {
                    var heading = CrowdDirection(map, current, occupied, directionOrder);
                    if (heading >= 0)
                    {
                        return (3, heading);
                    }
                }
            }
            if (rule == 'E')
            {
                var ideal = BestLocalOption(options);
                if (ideal.Cost.CompareTo(stay) < 0)
                {
                    return (1, ideal.Direction);
                }
            }
        }
        return (0, -1);
    }

    private static ThermalCost Cost(BodyState body, ThermalSite site, bool walk)
    {
        var forecast = ThermalBalance.Forecast(body, site, walk, HorizonMinutes);
        return (!forecast.IsAffordable, !forecast.SurvivedHorizon, forecast.CoreError, forecast.EnergyJoules);
    }

    private static Option BestLocalOption(ReadOnlySpan<Option> options)
    {
        var best = options[0];
        foreach (var option in options[1..])
        {
            var comparison = option.Cost.CompareTo(best.Cost);
            if (comparison == 0)
            {
                // Equally beneficial step targets prefer the one currently free. Staying wins a tie with both.
                comparison = best.Vacant.CompareTo(option.Vacant);
            }
            if (comparison < 0 || (comparison == 0 && option.TieOrder < best.TieOrder))
            {
                best = option;
            }
        }
        return best;
    }

    private readonly record struct DirectionComparer(int Heading) : IComparer<Option>
    {
        public int Compare(Option left, Option right)
        {
            if (Heading >= 0)
            {
                var angle = AngularDistance(left.Direction, Heading).CompareTo(AngularDistance(right.Direction, Heading));
                if (angle != 0)
                {
                    return angle;
                }
                var cost = left.Cost.CompareTo(right.Cost);
                if (cost != 0)
                {
                    return cost;
                }
            }
            return left.TieOrder.CompareTo(right.TieOrder);
        }
    }

    private static int AngularDistance(int direction, int heading)
    {
        var difference = Math.Abs(direction - heading);
        return Math.Min(difference, 6 - difference);
    }

    private static int CrowdDirection(IHexMap map, PenguinPosition current,
        IReadOnlySet<PenguinPosition> occupied, int[] directionOrder)
    {
        Span<int> counts = stackalloc int[6];
        counts.Clear();
        foreach (var position in occupied)
        {
            if (position != current && map.Distance(current, position) <= SearchRadius)
            {
                counts[ThermalDirections.Toward(current, position)]++;
            }
        }
        var largest = 0;
        var heading = -1;
        foreach (var direction in directionOrder)
        {
            if (counts[direction] > largest)
            {
                largest = counts[direction];
                heading = direction;
            }
        }
        return heading;
    }
}

/// <summary>Six sectors starting at east and increasing counterclockwise in the map's axial coordinates.</summary>
internal static class ThermalDirections
{
    internal static int Toward(PenguinPosition from, PenguinPosition to)
    {
        var dq = to.Q - from.Q;
        var dr = to.R - from.R;
        // Twice the physical dot product with each unit hex direction.
        ReadOnlySpan<int> projections = [2 * dq - dr, dq + dr, 2 * dr - dq, dr - 2 * dq, -dq - dr, dq - 2 * dr];
        var best = 0;
        for (var index = 1; index < projections.Length; index++)
        {
            if (projections[index] > projections[best])
            {
                best = index;
            }
        }
        // Sector boundaries belong to the clockwise sector, including the wrap from southeast to east.
        return best == 0 && projections[0] == projections[5] ? 5 : best;
    }

    internal static int Upwind(double windDirectionDegrees)
    {
        // Meteorological wind-from bearings of E, NE, NW, W, SW, SE are 90, 30, 330, 270, 210, 150 degrees.
        return (7 - (int)Math.Floor(windDirectionDegrees / 60) % 6) % 6;
    }
}
