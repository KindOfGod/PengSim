using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Model.Penguins;

/// <summary>Resolves local decisions against live occupancy, then settles one minute at the final sites.</summary>
internal sealed class ThermalColonyStep
{
    public bool IsExhausted { get; private set; }

    public PenguinPosition[] Advance(IHexMap map, IReadOnlyList<PenguinPosition> previous,
        IReadOnlyDictionary<ushort, IPenguin> penguins, HashSet<PenguinPosition> occupancy,
        ushort[] order, Random random, Weather weather, ThermalRuleSettings rules)
    {
        var positions = new PenguinPosition[previous.Count];
        random.Shuffle(order);
        foreach (var id in order)
        {
            var index = id - 1;
            var current = previous[index];
            var penguin = (IThermalPenguin)penguins[id];
            var destination = penguin.ChooseMove(map, current, occupancy, weather, rules, random);
            if (destination != current)
            {
                if (!occupancy.Add(destination))
                {
                    throw new InvalidOperationException("Thermal penguin selected an occupied destination.");
                }
                occupancy.Remove(current);
            }
            positions[index] = destination;
        }

        for (var index = 0; index < positions.Length; index++)
        {
            var penguin = (IThermalPenguin)penguins[(ushort)(index + 1)];
            penguin.Settle(map, previous[index], positions[index], occupancy, weather);
            IsExhausted |= penguin.IsExhausted;
        }
        return positions;
    }
}
