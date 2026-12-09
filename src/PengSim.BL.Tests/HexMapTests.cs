using PengSim.BL.Contracts;
using PengSim.BL.Model;

namespace PengSim.BL.Tests;

public sealed class HexMapTests
{
    private const int MaxTestedSide = 6;

    public static TheoryData<ushort, ushort, ushort> SideCombinations()
    {
        var data = new TheoryData<ushort, ushort, ushort>();
        for (ushort a = 1; a <= MaxTestedSide; a++)
        {
            for (ushort b = 1; b <= MaxTestedSide; b++)
            {
                for (ushort c = 1; c <= MaxTestedSide; c++)
                {
                    data.Add(a, b, c);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(SideCombinations))]
    public void Contains_matches_cell_count_and_side_lengths(ushort a, ushort b, ushort c)
    {
        IHexMap map = new HexMap(a, b, c);
        var cells = AllCells(map);

        Assert.Equal(map.CellCount, cells.Count);
        Assert.Equal(a, cells.Count(cell => cell.R == 0));
        Assert.Equal(a, cells.Count(cell => cell.R == map.MaxR));
        Assert.Equal(b, cells.Count(cell => cell.Q == 0));
        Assert.Equal(c, cells.Count(cell => cell.Q - cell.R == a - 1));
    }

    [Theory]
    [MemberData(nameof(SideCombinations))]
    public void Corners_and_center_lie_on_the_map(ushort a, ushort b, ushort c)
    {
        IHexMap map = new HexMap(a, b, c);
        (int Q, int R)[] corners =
        [
            (0, 0), (a - 1, 0), (map.MaxQ, c - 1),
            (map.MaxQ, map.MaxR), (c - 1, map.MaxR), (0, b - 1),
        ];

        Assert.All(corners, corner => Assert.True(map.Contains(corner.Q, corner.R)));
        Assert.True(map.Contains(map.Center.Q, map.Center.R));
    }

    [Theory]
    [MemberData(nameof(SideCombinations))]
    public void Distance_equals_breadth_first_steps_from_center(ushort a, ushort b, ushort c)
    {
        IHexMap map = new HexMap(a, b, c);
        var steps = new Dictionary<PenguinPosition, int> { [map.Center] = 0 };
        var queue = new Queue<PenguinPosition>([map.Center]);
        Span<PenguinPosition> buffer = stackalloc PenguinPosition[6];
        while (queue.TryDequeue(out var cell))
        {
            var neighborCount = map.GetNeighbors(cell, buffer);
            foreach (var neighbor in buffer[..neighborCount])
            {
                if (steps.TryAdd(neighbor, steps[cell] + 1))
                {
                    queue.Enqueue(neighbor);
                }
            }
        }

        Assert.Equal(map.CellCount, steps.Count);
        Assert.All(steps, entry => Assert.Equal(entry.Value, map.Distance(map.Center, entry.Key)));
    }

    [Fact]
    public void Neighbors_are_one_step_and_one_spacing_away()
    {
        IHexMap map = new HexMap(5, 5, 5);
        Span<PenguinPosition> buffer = stackalloc PenguinPosition[6];
        var neighbors = buffer[..map.GetNeighbors(map.Center, buffer)].ToArray();

        Assert.Equal(6, neighbors.Length);
        Assert.All(neighbors, neighbor => Assert.Equal(1, map.Distance(map.Center, neighbor)));
        Assert.All(neighbors, neighbor => Assert.Equal(1, map.SquaredEuclideanDistance(map.Center, neighbor)));
    }

    [Fact]
    public void Neighbors_keep_the_fixed_counterclockwise_order_from_the_east()
    {
        IHexMap map = new HexMap(5, 5, 5);
        var center = map.Center;
        Span<PenguinPosition> buffer = stackalloc PenguinPosition[6];
        var neighbors = buffer[..map.GetNeighbors(center, buffer)].ToArray();
        (int Q, int R)[] offsets = [(1, 0), (1, 1), (0, 1), (-1, 0), (-1, -1), (0, -1)];
        var expected = offsets.Select(offset => new PenguinPosition((ushort)(center.Q + offset.Q), (ushort)(center.R + offset.R)));

        Assert.Equal(expected, neighbors);
    }

    [Theory]
    [InlineData(0, 0, 3)]
    [InlineData(4, 4, 2)]
    [InlineData(4, 4, 10)]
    [InlineData(8, 2, 4)]
    public void Cells_in_radius_are_every_other_on_map_cell_within_the_radius_nearest_first(int q, int r, int radius)
    {
        IHexMap map = new HexMap(5, 5, 5);
        var position = new PenguinPosition((ushort)q, (ushort)r);
        var buffer = new PenguinPosition[map.CountCellsInRadius(radius)];
        var cells = buffer[..map.GetCellsInRadius(position, radius, buffer)];
        var expected = AllCells(map).Where(cell => cell != position && map.Distance(position, cell) <= radius);

        Assert.Equal(expected.ToHashSet(), cells.ToHashSet());
        Assert.Equal(cells.Length, cells.Distinct().Count());
        Assert.Equal(cells.OrderBy(cell => map.Distance(position, cell)), cells);
    }

    [Fact]
    public void Cells_in_radius_one_match_the_neighbors()
    {
        IHexMap map = new HexMap(4, 6, 3);
        Span<PenguinPosition> neighbors = stackalloc PenguinPosition[6];
        Span<PenguinPosition> ring = stackalloc PenguinPosition[6];
        foreach (var cell in AllCells(map))
        {
            var neighborCount = map.GetNeighbors(cell, neighbors);
            var ringCount = map.GetCellsInRadius(cell, 1, ring);

            Assert.Equal(neighbors[..neighborCount].ToArray(), ring[..ringCount].ToArray());
        }
    }

    [Fact]
    public void Round_to_cell_returns_the_cell_with_the_nearest_center()
    {
        IHexMap map = new HexMap(6, 6, 6);
        var cells = AllCells(map);
        var random = new Random(7);
        for (var sample = 0; sample < 500; sample++)
        {
            var q = 3 + random.NextDouble() * (map.MaxQ - 6);
            var r = q + (random.NextDouble() - 0.5) * 4;
            var nearest = cells.MinBy(cell => SquaredDistanceToPoint(cell, q, r));

            Assert.Equal(nearest, map.RoundToCell(q, r));
        }
    }

    [Fact]
    public void Centroid_of_a_ring_is_its_center_cell()
    {
        IHexMap map = new HexMap(7, 7, 7);
        var buffer = new PenguinPosition[map.CountCellsInRadius(2)];
        var ring = buffer[..map.GetCellsInRadius(map.Center, 2, buffer)];

        Assert.Equal(map.Center, map.GetCentroid(ring));
        Assert.Throws<ArgumentException>(() => map.GetCentroid([]));
    }

    [Fact]
    public void Neighbor_directions_point_east_then_counterclockwise_with_unit_length()
    {
        IHexMap map = new HexMap(5, 5, 5);
        Span<PenguinPosition> buffer = stackalloc PenguinPosition[6];
        var neighbors = buffer[..map.GetNeighbors(map.Center, buffer)].ToArray();
        var offsets = neighbors.Select(neighbor => map.GetCartesianOffset(map.Center, neighbor)).ToArray();
        var angles = offsets.Select(offset => Math.Atan2(offset.North, offset.East) * 180 / Math.PI).ToArray();

        Assert.Equal(map.NeighborDirections, offsets);
        Assert.All(offsets, offset => Assert.Equal(1, offset.East * offset.East + offset.North * offset.North, 1e-12));
        Assert.Equal([0, 60, 120, 180, -120, -60], angles.Select(angle => Math.Round(angle, 9)));
    }

    [Fact]
    public void Too_large_coordinates_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new HexMap(ushort.MaxValue, 1, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HexMap(1, 1, 0));
    }

    private static double SquaredDistanceToPoint(PenguinPosition cell, double q, double r)
    {
        var east = cell.Q - cell.R / 2.0 - (q - r / 2);
        var north = (cell.R - r) * Math.Sqrt(3) / 2;
        return east * east + north * north;
    }

    private static List<PenguinPosition> AllCells(IHexMap map)
    {
        var cells = new List<PenguinPosition>();
        for (var q = 0; q <= map.MaxQ; q++)
        {
            for (var r = 0; r <= map.MaxR; r++)
            {
                if (map.Contains(q, r))
                {
                    cells.Add(new PenguinPosition((ushort)q, (ushort)r));
                }
            }
        }

        return cells;
    }
}
