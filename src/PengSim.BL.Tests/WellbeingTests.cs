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
        IWellbeingPenguin bird = Create(new HuddleHyperparameters(2, 1, 1));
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
    [InlineData(2, 4)]
    [InlineData(3, 4)]
    public void Bird_stays_only_while_its_current_field_forecasts_a_positive_balance(int horizon, int stage)
    {
        IWellbeingPenguin bird = Create(new HuddleHyperparameters(1, 0, 1, (ushort)horizon));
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
        IWellbeingPenguin bird = Create(new HuddleHyperparameters(0, 1, 1));
        Assert.Equal(new PenguinPosition(5, 6), Plan(bird, [Center, new(6, 6)]));
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal(1d, state[2]);
    }

    [Fact]
    public void One_distant_bird_does_not_count_as_a_group()
    {
        IWellbeingPenguin bird = Create(HuddleHyperparameters.Default);
        Plan(bird, [Center, new(11, 5)]);
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal(4d, state[2]);
    }

    [Fact]
    public void Sight_search_crosses_a_worse_cell_to_reach_better_shelter()
    {
        IWellbeingPenguin bird = Create(new HuddleHyperparameters(1, 0, 10));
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
        IWellbeingPenguin bird = Create(new HuddleHyperparameters(1, 0, 10),
            keepTarget ? PenguinKind.PersistentHuddle : PenguinKind.MinimalHuddle);
        IHexMap line = new HexMap(16, 1, 1);
        Assert.Equal(new PenguinPosition(5, 0), Plan(bird, [new(4, 0), new(9, 0), new(10, 0)], line));
        Assert.Equal(new PenguinPosition(nextQ, 0), Plan(bird, [new(5, 0), new(9, 0), new(10, 0), new(1, 0), new(2, 0)], line));
        Assert.Equal(new PenguinPosition(4, 0), Plan(bird, [new(5, 0), new(1, 0), new(2, 0)], line));
    }

    [Theory]
    [InlineData(PenguinKind.DirectHuddle, 2)]
    [InlineData(PenguinKind.PersistentHuddle, 4)]
    public void Direct_bird_attempts_a_visible_group_across_a_blocked_corridor(PenguinKind kind, int expectedStage)
    {
        IWellbeingPenguin bird = Create(new HuddleHyperparameters(1, 0, 10), kind);
        IHexMap line = new HexMap(16, 1, 1);
        var step = Plan(bird, [new(2, 0), new(5, 0), new(9, 0), new(10, 0)], line);
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal((double)expectedStage, state[2]);
        if (kind == PenguinKind.DirectHuddle)
        {
            Assert.Equal(new PenguinPosition(3, 0), step);
        }
    }

    [Theory]
    [InlineData(PenguinKind.DirectHuddle, 6)]
    [InlineData(PenguinKind.ReevaluatingHuddle, 4)]
    public void Reconsidering_the_goal_can_prefer_a_new_group(PenguinKind kind, ushort expectedQ)
    {
        IWellbeingPenguin bird = Create(new HuddleHyperparameters(1, 0, 10), kind);
        IHexMap line = new HexMap(16, 1, 1);
        Assert.Equal(new PenguinPosition(5, 0), Plan(bird, [new(4, 0), new(9, 0), new(10, 0)], line));
        Assert.Equal(new PenguinPosition(expectedQ, 0),
            Plan(bird, [new(5, 0), new(9, 0), new(10, 0), new(0, 0), new(1, 0), new(2, 0)], line));
    }

    [Theory]
    [InlineData(PenguinKind.ReevaluatingHuddle, 9)]
    [InlineData(PenguinKind.ShelterHuddle, 11)]
    public void Fifth_shelter_row_can_favor_the_more_distant_group(PenguinKind kind, ushort expectedQ)
    {
        IWellbeingPenguin bird = Create(new HuddleHyperparameters(1, 0, 10), kind);
        IHexMap line = new HexMap(30, 1, 1);
        PenguinPosition[] positions =
            [new(10, 0), new(5, 0), new(6, 0), new(7, 0), new(8, 0),
                new(18, 0), new(19, 0), new(20, 0), new(21, 0), new(22, 0)];
        Assert.Equal(new PenguinPosition(expectedQ, 0), Plan(bird, positions, line));
    }

    [Theory]
    [InlineData(PenguinKind.ShelterHuddle, 5)]
    [InlineData(PenguinKind.LeewardHuddle, 7)]
    public void Leeward_bonus_can_favor_a_farther_sheltered_field(PenguinKind kind, ushort expectedQ)
    {
        IWellbeingPenguin bird = Create(HuddleHyperparameters.LeewardDefault, kind);
        IHexMap line = new HexMap(30, 1, 1);
        PenguinPosition[] positions =
            [new(6, 0), new(0, 0), new(1, 0), new(2, 0), new(3, 0), new(4, 0), new(14, 0), new(15, 0)];
        Assert.Equal(new PenguinPosition(expectedQ, 0), Plan(bird, positions, line));
    }

    [Theory]
    [InlineData(5, 3)]
    [InlineData(0, 4)]
    public void Bird_follows_the_group_to_the_north_in_south_wind(double windSpeed, int expectedStage)
    {
        IWellbeingPenguin bird = Create(HuddleHyperparameters.LeewardDefault, PenguinKind.WindFollowingHuddle);
        PenguinPosition[] positions = [Center, new(6, 5), new(7, 5)];
        bird.PrepareMoves(positions.ToHashSet(), new Random(42));
        ISimulationStep step = new SimulationStep(_map, Array.AsReadOnly(positions));
        var choice = bird.GetDesiredMoves(step, new Weather(180, windSpeed, -20)).First;
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal((double)expectedStage, state[2]);
        if (windSpeed > 0)
        {
            Assert.Equal(new PenguinPosition(6, 6), choice);
        }
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void Dense_edge_rule_gathers_sparse_birds_and_reserves_circling_for_dense_groups(bool dense, int stage)
    {
        IWellbeingPenguin bird = Create(HuddleHyperparameters.LeewardDefault, PenguinKind.DenseEdgeHuddle);
        PenguinPosition[] positions = dense
            ? [Center, new(6, 5), new(7, 5), new(7, 6), new(7, 7), new(6, 4), new(5, 4), new(5, 3), new(4, 4)]
            : [Center, new(8, 5)];
        bird.PrepareMoves(positions.ToHashSet(), new Random(42));
        ISimulationStep step = new SimulationStep(_map, Array.AsReadOnly(positions));
        var choice = bird.GetDesiredMoves(step, new Weather(180, 5, -20)).First;
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal((double)stage, state[2]);
        if (dense)
        {
            Assert.Equal(new PenguinPosition(6, 6), choice);
        }
    }

    private static IWellbeingPenguin Create(HuddleHyperparameters hyperparameters, PenguinKind kind = PenguinKind.MinimalHuddle)
    {
        return (IWellbeingPenguin)new PenguinFactory().Create(kind, 1, hyperparameters);
    }

    private PenguinPosition? Plan(IWellbeingPenguin bird, PenguinPosition[] positions, IHexMap? map = null)
    {
        bird.PrepareMoves(positions.ToHashSet(), new Random(42));
        ISimulationStep step = new SimulationStep(map ?? _map, Array.AsReadOnly(positions));
        return bird.GetDesiredMoves(step, EastWind).First;
    }
}
