using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Penguins;

namespace PengSim.BL.Tests;

public sealed class WellbeingTests
{
    // Sum of 6d / d² neighbor slots and of 1.5 / d² wind slots over the five rings.
    private const double NeighborSlots = 6 * (1 + 1.0 / 2 + 1.0 / 3 + 1.0 / 4 + 1.0 / 5);
    private const double WindSlots = 1.5 * (1 + 1.0 / 4 + 1.0 / 9 + 1.0 / 16 + 1.0 / 25);
    private static readonly Weather EastWind = new(90, 1, 1);
    private static readonly PenguinPosition Center = new(5, 5);
    private readonly IHexMap _map = new HexMap(12, 12, 12);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 2)]
    [InlineData(15, 0)]
    public void Shared_score_without_a_bird_matches_a_fresh_score_without_it(ushort sight, int windSpeed)
    {
        var settings = new HuddleHyperparameters(2, 3, sight);
        var weather = new Weather(90, windSpeed, 0.75);
        PenguinPosition[] positions = [new(6, 5), new(5, 6), new(8, 5), new(11, 5), new(6, 6), new(7, 4)];
        var state = State(positions.ToHashSet(), weather);
        foreach (var observer in positions)
        {
            var expected = HuddleScoring.FieldScore(settings, state, Center, without: observer);
            Assert.Equal(expected, HuddleScoring.FieldScoreWithout(settings, state, Center, observer), 12);
        }
        Assert.Single(state.FieldScores);
    }

    [Fact]
    public void Wind_cover_counts_each_flank_at_one_quarter_on_every_ring()
    {
        var settings = new HuddleHyperparameters(0, 1, 1);
        foreach (var bearing in new[] { 30, 90, 150, 210, 270, 330 })
        {
            var weather = new Weather(bearing, 1, 1);
            var occupied = new HashSet<PenguinPosition>();
            var baseline = HuddleScoring.FieldScore(settings, State(occupied, weather), Center);
            for (ushort radius = 1; radius <= 5; radius++)
            {
                var cells = _map.GetRingTriplet(Center, weather.UpwindDirection, radius);
                var front = cells.Front!.Value;
                Assert.Equal(_map.GetCellInDirection(Center, weather.UpwindDirection, radius), front);
                Assert.NotEqual(cells.Left, cells.Right);
                occupied.Clear();
                occupied.Add(front);
                var fullChange = 2.0 / (radius * radius);
                Assert.Equal(baseline + fullChange, HuddleScoring.FieldScore(settings, State(occupied, weather), Center), 12);
                foreach (var flank in new[] { cells.Left!.Value, cells.Right!.Value })
                {
                    Assert.Equal(radius, _map.Distance(Center, flank));
                    Assert.Equal(1, _map.Distance(front, flank));
                    occupied.Clear();
                    occupied.Add(flank);
                    Assert.Equal(baseline + fullChange / 4, HuddleScoring.FieldScore(settings, State(occupied, weather), Center), 12);
                }
            }
        }
    }

    [Fact]
    public void Field_influence_reaches_ring_five_and_stops_before_ring_six_with_short_sight()
    {
        var settings = new HuddleHyperparameters(1, 0, 1);
        var occupied = new HashSet<PenguinPosition> { Center, new(10, 5), new(11, 5) };
        var score = HuddleScoring.FieldScore(settings, State(occupied, new Weather(90, 0, 0)), Center, without: Center);
        Assert.Equal(1.0 / 25, score);
    }

    [Fact]
    public void Direct_cover_with_open_flanks_retains_half_the_wind_weight()
    {
        var settings = new HuddleHyperparameters(0, 1, 1);
        var occupied = new HashSet<PenguinPosition> { new(6, 5), new(7, 5), new(8, 5), new(9, 5), new(10, 5) };
        Assert.Equal(WindSlots / 3, HuddleScoring.FieldScore(settings, State(occupied, EastWind), Center), 12);
        Assert.Equal(0, HuddleScoring.FieldScore(settings, State(occupied, new Weather(90, 0, 1)), Center));
    }

    [Fact]
    public void Missing_front_and_off_map_flanks_contribute_exposure_on_their_own_rings()
    {
        IHexMap line = new HexMap(6, 1, 1);
        var settings = new HuddleHyperparameters(0, 1, 1);
        var occupied = new HashSet<PenguinPosition> { new(1, 0), new(3, 0) };
        // At double wind the two exposed flanks cost one per ring. An occupied front offsets that cost.
        var state = new StepState(line, [new(0, 0)], occupied, new Weather(90, 2, 0));
        var score = HuddleScoring.FieldScore(settings, state, new(0, 0));
        Assert.Equal(-3 * (1.0 / 4 + 1.0 / 16 + 1.0 / 25), score, 12);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(1, 2)]
    [InlineData(0.5, 1.25)]
    public void Weather_multiplies_only_exposure(double wind, double cold)
    {
        var settings = new HuddleHyperparameters(2, 2, 1);
        var weather = new Weather(90, wind, cold);
        var cells = new HashSet<PenguinPosition>();
        var expectedEmpty = -0.5 * (NeighborSlots * cold + WindSlots * wind);
        Assert.Equal(expectedEmpty, HuddleScoring.FieldScore(settings, State(cells, weather), Center), 12);
        var fullReward = 0.5 * (NeighborSlots + (wind == 0 ? 0 : WindSlots));
        Assert.Equal(fullReward, HuddleScoring.FieldScore(settings, State(FullInfluenceArea(), weather), Center), 12);
    }

    [Fact]
    public void Maximum_weights_give_equal_shares_under_extreme_exposure()
    {
        var settings = new HuddleHyperparameters(ushort.MaxValue, ushort.MaxValue, 5);
        var score = HuddleScoring.FieldScore(settings, State(new HashSet<PenguinPosition>(), new Weather(90, 2, 2)), Center);
        Assert.Equal(-(NeighborSlots + WindSlots), score, 12);
    }

    [Theory]
    [InlineData(2, 1, 1)]
    [InlineData(4, 2, 1)]
    [InlineData(2, 1, 0)]
    public void Empty_field_cost_uses_the_two_shares_even_in_calm_weather(ushort neighbor, ushort wind, int windSpeed)
    {
        var settings = new HuddleHyperparameters(neighbor, wind, 5);
        var weather = new Weather(90, windSpeed, 1);
        var score = HuddleScoring.FieldScore(settings, State(new HashSet<PenguinPosition>(), weather), Center);
        Assert.Equal(-(2 * NeighborSlots + windSpeed * WindSlots) / 3, score, 12);
    }

    [Fact]
    public void Three_neighbors_can_still_leave_the_bird_cooling_in_wind()
    {
        IPenguin bird = Create(new HuddleHyperparameters(2, 1, 1));
        var others = new HashSet<PenguinPosition> { Center, new(4, 5), new(5, 4), new(5, 6) };
        bird.Settle(State(others, EastWind));
        bird.Settle(State(others, EastWind));
        var state = new double[3];
        bird.WriteState(state);
        var initialScore = state[1];
        Assert.True(initialScore < 0);
        Assert.Equal(2 * initialScore, state[0]);
        others.Remove(new(4, 5));
        others.Add(new(6, 5));
        bird.Settle(State(others, EastWind));
        bird.WriteState(state);
        Assert.Equal(initialScore + 2.0 / 3, state[1], 12);
        Assert.Equal(3 * initialScore + 2.0 / 3, state[0], 12);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 4)]
    [InlineData(3, 4)]
    public void Bird_stays_only_while_its_current_field_forecasts_a_positive_balance(int horizon, int stage)
    {
        IPenguin bird = Create(new HuddleHyperparameters(1, 0, 1, (ushort)horizon));
        var full = FullInfluenceArea();
        for (var i = 0; i < 3; i++)
        {
            bird.Settle(State(full, EastWind));
        }
        bird.Settle(State(new HashSet<PenguinPosition> { Center }, EastWind));
        var destination = Plan(bird, [Center]);
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal((double)stage, state[2]);
        Assert.Equal(stage == 1, destination == Center);
    }

    [Fact]
    public void Safe_local_neighbor_precedes_group_search()
    {
        IPenguin bird = Create(new HuddleHyperparameters(0, 1, 1));
        Assert.Equal(new PenguinPosition(5, 6), Plan(bird, [Center, new(6, 6), new(7, 6)]));
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal(1d, state[2]);
    }

    [Fact]
    public void A_distant_lone_bird_is_a_shelter_target_while_gathering()
    {
        IPenguin bird = Create(HuddleHyperparameters.Default);
        Assert.Equal(new PenguinPosition(6, 5), Plan(bird, [Center, new(11, 5)]));
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal(2d, state[2]);
    }

    [Fact]
    public void Sight_search_crosses_a_worse_cell_to_reach_better_shelter()
    {
        IPenguin bird = Create(new HuddleHyperparameters(1, 0, 10));
        IHexMap line = new HexMap(16, 1, 1);
        PenguinPosition[] positions = [new(4, 0), new(3, 0), new(8, 0), new(9, 0), new(10, 0)];
        var destination = Plan(bird, positions, line);
        Assert.Equal(new PenguinPosition(5, 0), destination);
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal(2d, state[2]);
    }

    [Fact]
    public void Bird_steps_toward_a_visible_group_across_a_blocked_corridor()
    {
        IPenguin bird = Create(new HuddleHyperparameters(1, 0, 10));
        IHexMap line = new HexMap(16, 1, 1);
        Assert.Equal(new PenguinPosition(3, 0), Plan(bird, [new(2, 0), new(5, 0), new(9, 0), new(10, 0)], line));
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal(2d, state[2]);
    }

    [Fact]
    public void Bird_chooses_its_goal_afresh_each_step()
    {
        IPenguin bird = Create(new HuddleHyperparameters(1, 0, 10));
        IHexMap line = new HexMap(16, 1, 1);
        Assert.Equal(new PenguinPosition(5, 0), Plan(bird, [new(4, 0), new(9, 0), new(10, 0)], line));
        Assert.Equal(new PenguinPosition(4, 0),
            Plan(bird, [new(5, 0), new(9, 0), new(10, 0), new(0, 0), new(1, 0), new(2, 0)], line));
    }

    [Fact]
    public void Fifth_shelter_row_can_favor_the_more_distant_group()
    {
        IPenguin bird = Create(new HuddleHyperparameters(1, 0, 10));
        IHexMap line = new HexMap(30, 1, 1);
        PenguinPosition[] positions =
            [new(10, 0), new(5, 0), new(6, 0), new(7, 0), new(8, 0),
                new(18, 0), new(19, 0), new(20, 0), new(21, 0), new(22, 0)];
        Assert.Equal(new PenguinPosition(11, 0), Plan(bird, positions, line));
    }

    [Fact]
    public void Leeward_bonus_can_favor_a_farther_sheltered_field()
    {
        IPenguin bird = Create(HuddleHyperparameters.Default);
        IHexMap line = new HexMap(30, 1, 1);
        PenguinPosition[] positions =
            [new(6, 0), new(0, 0), new(1, 0), new(2, 0), new(3, 0), new(4, 0), new(14, 0), new(15, 0)];
        Assert.Equal(new PenguinPosition(7, 0), Plan(bird, positions, line));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void Dense_edge_rule_gathers_sparse_birds_and_reserves_circling_for_dense_groups(bool dense, int stage)
    {
        IPenguin bird = Create(HuddleHyperparameters.Default);
        PenguinPosition[] positions = dense
            ? [Center, new(6, 5), new(7, 5), new(7, 6), new(7, 7), new(6, 4), new(5, 4), new(5, 3), new(4, 4)]
            : [Center, new(8, 5)];
        bird.PrepareStep(new Random(42));
        var choice = bird.GetDesiredMoves(new StepState(_map, positions, positions.ToHashSet(), new Weather(180, 1, 1)))[0];
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal((double)stage, state[2]);
        if (dense)
        {
            Assert.Equal(new PenguinPosition(6, 6), choice);
        }
    }

    private IReadOnlySet<PenguinPosition> FullInfluenceArea()
    {
        var cells = new PenguinPosition[_map.CountCellsInRadius(5)];
        var count = _map.GetCellsInRadius(Center, 5, cells);
        return cells[..count].ToHashSet();
    }

    private static IPenguin Create(HuddleHyperparameters hyperparameters)
    {
        return new PenguinFactory().Create(PenguinKind.Huddle, 1, hyperparameters);
    }

    /// <summary>A snapshot in which penguin 1 stands on <see cref="Center"/> and the given cells are occupied.</summary>
    private StepState State(IReadOnlySet<PenguinPosition> occupied, Weather weather)
    {
        return new StepState(_map, [Center], occupied, weather);
    }

    private PenguinPosition Plan(IPenguin bird, PenguinPosition[] positions, IHexMap? map = null)
    {
        bird.PrepareStep(new Random(42));
        return bird.GetDesiredMoves(new StepState(map ?? _map, positions, positions.ToHashSet(), EastWind))[0];
    }
}
