using PengSim.BL.Contracts;

namespace PengSim.BL.Model.Distributions;

/// <summary>Samples uniformly from a centered hexagon with half the side lengths of the map.</summary>
internal sealed class CenteredUniformDistribution : IPenguinDistribution
{
    private readonly IHexMap _region;
    private readonly Random _random;
    private readonly int _offsetQ;
    private readonly int _offsetR;

    public CenteredUniformDistribution(IHexMap map, Random random)
    {
        _region = CreateRegion(map);
        _random = random;
        _offsetQ = (map.MaxQ - _region.MaxQ) / 2;
        _offsetR = (map.MaxR - _region.MaxR) / 2;
    }

    /// <inheritdoc />
    public PenguinPosition Sample()
    {
        var cell = _region.GetRandomPosition(_random);
        return new PenguinPosition((ushort)(cell.Q + _offsetQ), (ushort)(cell.R + _offsetR));
    }

    internal static IHexMap CreateRegion(IHexMap map)
    {
        return new HexMap((ushort)((map.SideA + 1) / 2), (ushort)((map.SideB + 1) / 2),
            (ushort)((map.SideC + 1) / 2));
    }
}
