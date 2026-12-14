using System.Collections.Concurrent;
using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Penguins;

namespace PengSim.BL.Tests;

public sealed class WellbeingTests
{
    private static readonly Weather EastWind = FromFactors(90, 1, 1);
    private static readonly PenguinPosition Center = new(5, 5);
    private readonly IHexMap _map = new HexMap(12, 12, 12);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 2)]
    [InlineData(15, 0)]
    public void Shared_target_score_excludes_each_observer_and_its_wind_cover(ushort sight, int windSpeed)
    {
        var settings = new HuddleHyperparameters(2, 3, sight);
        var weather = FromFactors(90, windSpeed, 0.75);
        PenguinPosition[] positions = [new(6, 5), new(5, 6), new(8, 5), new(11, 5), new(6, 6), new(7, 4)];
        var occupied = positions.ToHashSet();
        var scores = new ConcurrentDictionary<PenguinPosition, long>();
        foreach (var observer in positions)
        {
            var context = new ShelterContext(_map, positions, observer, occupied, weather, 0);
            var others = positions.Where(cell => cell != observer).ToHashSet();
            var expected = HuddleScoring.FieldScore(settings, _map, Center, null, others, weather);
            Assert.Equal(expected, HuddleScoring.TargetScore(settings, context, Center, scores));
        }
        Assert.Single(scores);
    }

    [Fact]
    public void Wind_cover_counts_each_flank_at_one_quarter_on_every_ring()
    {
        var settings = new HuddleHyperparameters(0, 1, 5);
        foreach (var bearing in new[] { 30, 90, 150, 210, 270, 330 })
        {
            var weather = FromFactors(bearing, 1, 1);
            var occupied = new HashSet<PenguinPosition>();
            var baseline = HuddleScoring.FieldScore(settings, _map, Center, null, occupied, weather);
            for (ushort radius = 1; radius <= 5; radius++)
            {
                var cells = _map.GetRingTriplet(Center, weather.UpwindDirection, radius);
                var front = cells.Front!.Value;
                Assert.Equal(_map.GetCellInDirection(Center, weather.UpwindDirection, radius), front);
                Assert.NotEqual(cells.Left, cells.Right);
                occupied.Clear();
                occupied.Add(front);
                var fullChange = 2 * HuddleScoring.Scale / radius;
                Assert.Equal(baseline + fullChange, HuddleScoring.FieldScore(settings, _map, Center, null, occupied, weather));
                foreach (var flank in new[] { cells.Left!.Value, cells.Right!.Value })
                {
                    Assert.Equal(radius, _map.Distance(Center, flank));
                    Assert.Equal(1, _map.Distance(front, flank));
                    occupied.Clear();
                    occupied.Add(flank);
                    Assert.Equal(baseline + fullChange / 4, HuddleScoring.FieldScore(settings, _map, Center, null, occupied, weather));
                }
            }
        }
    }

    [Fact]
    public void Direct_cover_with_open_flanks_retains_half_the_wind_weight()
    {
        var settings = new HuddleHyperparameters(0, 1, 1);
        var occupied = new HashSet<PenguinPosition> { new(6, 5) };
        Assert.Equal(HuddleScoring.Scale / 2, HuddleScoring.FieldScore(settings, _map, Center, null, occupied, EastWind));
        Assert.Equal(0, HuddleScoring.FieldScore(settings, _map, Center, null, occupied, FromFactors(90, 0, 1)));
    }

    [Theory]
    [InlineData(0, 0, 0, -12)]
    [InlineData(1, 0, 0, -12)]
    [InlineData(1, 0.5, -7.5, 1.5)]
    [InlineData(1, 1, -15, 15)]
    [InlineData(2, 1, -18, 15)]
    [InlineData(1, 2, -27, 27)]
    [InlineData(0.5, 1.25, -16.5, 18)]
    public void Weather_sets_exposure_and_the_value_of_neighbors(double wind, double cold, double expectedEmpty,
        double expectedFull)
    {
        var settings = new HuddleHyperparameters(2, 2, 1);
        var weather = FromFactors(90, wind, cold);
        var cells = new HashSet<PenguinPosition>();
        Assert.Equal(expectedEmpty * HuddleScoring.Scale, HuddleScoring.FieldScore(settings, _map, Center, null, cells, weather));
        var ring = new PenguinPosition[6];
        _map.GetNeighbors(Center, ring);
        Assert.Equal(expectedFull * HuddleScoring.Scale, HuddleScoring.FieldScore(settings, _map, Center, null, ring.ToHashSet(), weather));
    }

    [Fact]
    public void Extreme_exposure_keeps_the_full_score_at_maximum_weights()
    {
        var settings = new HuddleHyperparameters(ushort.MaxValue, ushort.MaxValue, 5);
        var score = HuddleScoring.FieldScore(settings, _map, Center, null, new HashSet<PenguinPosition>(), FromFactors(90, 2, 2));
        // Five rings with six weighted cells each, plus 1.5 wind slots times (1 + 1/2 + ... + 1/5).
        Assert.Equal(-2L * ushort.MaxValue * (30 * HuddleScoring.Scale + 82200), score);
    }

    [Fact]
    public void Harshest_accepted_weather_keeps_the_full_score_at_maximum_weights()
    {
        var settings = new HuddleHyperparameters(ushort.MaxValue, ushort.MaxValue, 5);
        var weather = new Weather(90, Weather.MaxWindSpeedMetersPerSecond, Weather.MinTemperatureCelsius);
        var score = HuddleScoring.FieldScore(settings, _map, Center, null, new HashSet<PenguinPosition>(), weather);
        // 120 m/s is wind strength 6.15 and -90 °C is cold strength 6.02, so the factors exceed 2 without overflow.
        Assert.Equal(-ushort.MaxValue * (7200L * 602 + 822L * 615), score);
    }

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
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Bird_stays_only_while_its_capped_wellbeing_forecasts_a_positive_balance(int horizon, bool stays)
    {
        // Ten sheltered steps are capped at one sheltered field, 6. Two of six neighbors score -2 per step.
        IWellbeingPenguin bird = Create(new HuddleHyperparameters(1, 0, 1, (ushort)horizon));
        var full = new PenguinPosition[6];
        _map.GetNeighbors(Center, full);
        for (var i = 0; i < 10; i++)
        {
            bird.Settle(_map, Center, full.ToHashSet(), EastWind);
        }
        Assert.Equal(stays, Plan(bird, [Center, new(6, 5), new(4, 5)]) == Center);
    }

    [Fact]
    public void Wellbeing_is_capped_at_one_sheltered_field_on_both_sides()
    {
        var settings = new HuddleHyperparameters(1, 0, 1);
        IWellbeingPenguin bird = Create(settings);
        var full = new PenguinPosition[6];
        _map.GetNeighbors(Center, full);
        var state = new double[3];
        for (var i = 0; i < 100; i++)
        {
            bird.Settle(_map, Center, full.ToHashSet(), EastWind);
        }
        bird.WriteState(state);
        Assert.Equal((double)HuddleScoring.ShelteredScore(settings) / HuddleScoring.Scale, state[0]);
        for (var i = 0; i < 100; i++)
        {
            bird.Settle(_map, Center, new HashSet<PenguinPosition> { Center }, EastWind);
        }
        bird.WriteState(state);
        Assert.Equal(-6d, state[0]);
    }

    [Fact]
    public void Comfortable_air_makes_neighbors_cost_and_ignores_the_wind()
    {
        var settings = new HuddleHyperparameters(2, 2, 1);
        var comfortable = FromFactors(90, 1, 0);
        var upwindNeighbor = new HashSet<PenguinPosition> { new(6, 5) };
        Assert.Equal(0, HuddleScoring.FieldScore(settings, _map, Center, null, new HashSet<PenguinPosition>(), comfortable));
        Assert.Equal(-2 * HuddleScoring.Scale, HuddleScoring.FieldScore(settings, _map, Center, null, upwindNeighbor, comfortable));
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
    public void A_distant_lone_bird_is_a_shelter_target_while_gathering()
    {
        IWellbeingPenguin bird = Create(HuddleHyperparameters.Default);
        Assert.Equal(new PenguinPosition(6, 5), Plan(bird, [Center, new(11, 5)]));
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal(2d, state[2]);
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

    [Fact]
    public void Bird_steps_toward_a_visible_group_across_a_blocked_corridor()
    {
        IWellbeingPenguin bird = Create(new HuddleHyperparameters(1, 0, 10));
        IHexMap line = new HexMap(16, 1, 1);
        Assert.Equal(new PenguinPosition(3, 0), Plan(bird, [new(2, 0), new(5, 0), new(9, 0), new(10, 0)], line));
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal(2d, state[2]);
    }

    [Fact]
    public void Bird_chooses_its_goal_afresh_each_step()
    {
        IWellbeingPenguin bird = Create(new HuddleHyperparameters(1, 0, 10));
        IHexMap line = new HexMap(16, 1, 1);
        Assert.Equal(new PenguinPosition(5, 0), Plan(bird, [new(4, 0), new(9, 0), new(10, 0)], line));
        Assert.Equal(new PenguinPosition(4, 0),
            Plan(bird, [new(5, 0), new(9, 0), new(10, 0), new(0, 0), new(1, 0), new(2, 0)], line));
    }

    [Fact]
    public void Fifth_shelter_row_can_favor_the_more_distant_group()
    {
        IWellbeingPenguin bird = Create(new HuddleHyperparameters(1, 0, 10));
        IHexMap line = new HexMap(30, 1, 1);
        PenguinPosition[] positions =
            [new(10, 0), new(5, 0), new(6, 0), new(7, 0), new(8, 0),
                new(18, 0), new(19, 0), new(20, 0), new(21, 0), new(22, 0)];
        Assert.Equal(new PenguinPosition(11, 0), Plan(bird, positions, line));
    }

    [Fact]
    public void Leeward_bonus_can_favor_a_farther_sheltered_field()
    {
        IWellbeingPenguin bird = Create(HuddleHyperparameters.Default);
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
        IWellbeingPenguin bird = Create(HuddleHyperparameters.Default);
        PenguinPosition[] positions = dense
            ? [Center, new(6, 5), new(7, 5), new(7, 6), new(7, 7), new(6, 4), new(5, 4), new(5, 3), new(4, 4)]
            : [Center, new(8, 5)];
        bird.PrepareMoves(positions.ToHashSet(), new Random(42), new());
        ISimulationStep step = new SimulationStep(_map, Array.AsReadOnly(positions));
        var choice = bird.GetDesiredMoves(step, FromFactors(180, 1, 1)).First;
        var state = new double[3];
        bird.WriteState(state);
        Assert.Equal((double)stage, state[2]);
        if (dense)
        {
            Assert.Equal(new PenguinPosition(6, 6), choice);
        }
    }

    private static IWellbeingPenguin Create(HuddleHyperparameters hyperparameters)
    {
        return (IWellbeingPenguin)new PenguinFactory().Create(PenguinKind.Huddle, 1, hyperparameters);
    }

    private PenguinPosition? Plan(IWellbeingPenguin bird, PenguinPosition[] positions, IHexMap? map = null)
    {
        bird.PrepareMoves(positions.ToHashSet(), new Random(42), new());
        ISimulationStep step = new SimulationStep(map ?? _map, Array.AsReadOnly(positions));
        return bird.GetDesiredMoves(step, EastWind).First;
    }

    /// <summary>Creates the weather that has the given wind and cold strengths, where 1 is normal.</summary>
    private static Weather FromFactors(double bearing, double windStrength, double coldStrength)
    {
        return new Weather(
            bearing,
            windStrength * Weather.NormalWindSpeedMetersPerSecond,
            Weather.NoColdTemperatureCelsius
            - coldStrength * (Weather.NoColdTemperatureCelsius - Weather.NormalTemperatureCelsius));
    }
}
