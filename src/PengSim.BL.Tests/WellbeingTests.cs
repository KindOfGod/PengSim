using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Penguins;

namespace PengSim.BL.Tests;

public sealed class WellbeingTests
{
    private static readonly Weather EastWind = new(90, 5, -20);
    private static readonly PenguinPosition Center = new(5, 5);
    private readonly IHexMap _map = new HexMap(12, 12, 12);

    [Fact]
    public void Three_neighbors_can_still_leave_the_bird_cooling_in_wind()
    {
        IWellbeingPenguin bird = new WellbeingPenguin(1, new HuddleSettings(2, 1, 1));
        var others = new HashSet<PenguinPosition> { Center, new(4, 5), new(5, 4), new(5, 6) };
        bird.Settle(_map, Center, others, EastWind);
        bird.Settle(_map, Center, others, EastWind);
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal(new double[] { -2, -1, 0 }, state);
        others.Remove(new(4, 5));
        others.Add(new(6, 5));
        bird.Settle(_map, Center, others, EastWind);
        bird.WriteState(state);
        Assert.Equal(new double[] { -1, 1, 0 }, state);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 3)]
    [InlineData(3, 3)]
    public void Bird_stays_only_while_its_current_field_forecasts_a_positive_balance(int horizon, int stage)
    {
        IWellbeingPenguin bird = new WellbeingPenguin(1, new HuddleSettings(1, 0, 1, (ushort)horizon));
        var full = new PenguinPosition[6];
        _map.GetNeighbors(Center, full);
        for (var i = 0; i < 3; i++)
        {
            bird.Settle(_map, Center, full.ToHashSet(), EastWind);
        }
        bird.Settle(_map, Center, new HashSet<PenguinPosition> { Center }, EastWind);
        var destination = Plan(bird, [Center]);
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal((double)stage, state[2]);
        Assert.Equal(stage == 1, destination == Center);
    }

    [Fact]
    public void Safe_local_neighbor_precedes_group_search()
    {
        IWellbeingPenguin bird = new WellbeingPenguin(1, new HuddleSettings(0, 1, 1));
        Assert.Equal(new PenguinPosition(5, 6), Plan(bird, [Center, new(6, 6)]));
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal(1d, state[2]);
    }

    [Fact]
    public void One_distant_bird_does_not_count_as_a_group()
    {
        IWellbeingPenguin bird = new WellbeingPenguin(1, HuddleSettings.Default);
        Plan(bird, [Center, new(11, 5)]);
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal(3d, state[2]);
    }

    [Fact]
    public void Sight_search_crosses_a_worse_cell_to_reach_better_shelter()
    {
        IWellbeingPenguin bird = new WellbeingPenguin(1, new HuddleSettings(1, 0, 10));
        IHexMap line = new HexMap(16, 1, 1);
        PenguinPosition[] positions = [new(4, 0), new(3, 0), new(8, 0), new(9, 0), new(10, 0)];
        var destination = Plan(bird, positions, line);
        Assert.Equal(new PenguinPosition(5, 0), destination);
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal(2d, state[2]);
    }

    [Theory]
    [InlineData(true, 6)]
    [InlineData(false, 4)]
    public void Persistent_bird_keeps_eastern_group_when_a_closer_western_group_appears(bool keepTarget, ushort nextQ)
    {
        IWellbeingPenguin bird = new WellbeingPenguin(1, new HuddleSettings(1, 0, 10), keepTarget);
        IHexMap line = new HexMap(16, 1, 1);
        Assert.Equal(new PenguinPosition(5, 0), Plan(bird, [new(4, 0), new(9, 0), new(10, 0)], line));
        Assert.Equal(new PenguinPosition(nextQ, 0), Plan(bird, [new(5, 0), new(9, 0), new(10, 0), new(1, 0), new(2, 0)], line));
        Assert.Equal(new PenguinPosition(4, 0), Plan(bird, [new(5, 0), new(1, 0), new(2, 0)], line));
    }

    private PenguinPosition? Plan(IWellbeingPenguin bird, PenguinPosition[] positions, IHexMap? map = null)
    {
        bird.PrepareMoves(positions.ToHashSet(), new Random(42));
        ISimulationStep step = new SimulationStep(map ?? _map, Array.AsReadOnly(positions));
        return bird.GetDesiredMoves(step, EastWind).First;
    }
}
