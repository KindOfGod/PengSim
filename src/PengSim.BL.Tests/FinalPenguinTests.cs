using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Logger;
using PengSim.BL.Model.Penguins;
using PengSim.BL.Serialization;
using Xunit.Abstractions;

namespace PengSim.BL.Tests;

/// <summary>Tests the final penguin through its public interface: field score, wellbeing and the planning stages.</summary>
public sealed class FinalPenguinTests(ITestOutputHelper output)
{
    /// <summary>The sum of 1/d over the five rings, so an empty or full neighborhood scores ±6 times this.</summary>
    private const double RingSum = 1 + 1.0 / 2 + 1.0 / 3 + 1.0 / 4 + 1.0 / 5;

    private const int WellbeingColumn = 0;
    private const int AccFieldScoreColumn = 1;
    private const int FieldScoreColumn = 2;
    private const int StageColumn = 3;

    private static readonly PenguinPosition Center = new(5, 5);
    private static readonly HuddleHyperparameters NeighborsOnly = new(1, 0, 15);
    private static readonly HuddleHyperparameters WindOnly = new(0, 1, 15);
    private readonly IHexMap _map = new HexMap(12, 12, 12);

    [Theory]
    [InlineData(42)]
    [InlineData(43)]
    [InlineData(44)]
    public void Birds_form_groups_and_replay_every_parallel_step(ushort seed)
    {
        ISimulationParametersCodec codec = new SimulationParametersCodec(new EnvironmentFunctionFactory());
        var code = $"19y19y19y50y0y1y{seed:X}y64y0z2328y0z64y0z64";
        using var first = new SimulationEngine(codec, new PenguinFactory(), new PenguinDistributionFactory(), new LoggerFactory());
        using var replay = new SimulationEngine(codec, new PenguinFactory(), new PenguinDistributionFactory(), new LoggerFactory());
        first.CreateSimulation(code, LoggingKind.None, 1).Exec();
        replay.CreateSimulation(codec.Encode(first.Parameters!), LoggingKind.None, 1).Exec();
        for (var i = 0; i < first.Iterations.Count; i++)
        {
            var cells = first.Iterations[i].Positions;
            Assert.Equal(cells.ToArray(), replay.Iterations[i].Positions.ToArray());
            Assert.Equal(cells.Count, cells.Distinct().Count());
        }
        var initial = CountSocialBirds(first.Iterations[0]);
        var final = CountSocialBirds(first.Iterations[^1]);
        output.WriteLine($"Birds with direct neighbors: {initial} -> {final} of 80.");
        Assert.True(final > initial);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Empty_rings_cost_the_cold_for_every_slot(double cold)
    {
        var score = SettledState(NeighborsOnly, [Center], new Weather(90, 0, cold))[FieldScoreColumn];
        Assert.Equal(-6 * cold * RingSum, score, 12);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Full_rings_earn_one_per_slot_whatever_the_cold(double cold)
    {
        PenguinPosition[] positions = [Center, .. CellsInRadius(5)];
        var score = SettledState(NeighborsOnly, positions, new Weather(90, 0, cold))[FieldScoreColumn];
        Assert.Equal(6 * RingSum, score, 12);
    }

    [Fact]
    public void Wind_cover_counts_the_upwind_slot_fully_and_each_flank_at_one_quarter()
    {
        foreach (var bearing in new[] { 30, 90, 150, 210, 270, 330 })
        {
            var weather = new Weather(bearing, 1, 1);
            var baseline = SettledState(WindOnly, [Center], weather)[FieldScoreColumn];
            for (ushort radius = 1; radius <= 5; radius++)
            {
                var (front, left, right) = _map.GetRingTriplet(Center, weather.UpwindDirection, radius);
                var fullChange = 2.0 / (radius * radius);
                Assert.Equal(baseline + fullChange, SettledState(WindOnly, [Center, front!.Value], weather)[FieldScoreColumn], 12);
                Assert.Equal(baseline + fullChange / 4, SettledState(WindOnly, [Center, left!.Value], weather)[FieldScoreColumn], 12);
                Assert.Equal(baseline + fullChange / 4, SettledState(WindOnly, [Center, right!.Value], weather)[FieldScoreColumn], 12);
            }
        }
    }

    [Fact]
    public void Open_upwind_slots_cost_the_wind_strength()
    {
        const double windSlots = 1.5 * (1 + 1.0 / 4 + 1.0 / 9 + 1.0 / 16 + 1.0 / 25);
        Assert.Equal(-2 * windSlots, SettledState(WindOnly, [Center], new Weather(90, 2, 1))[FieldScoreColumn], 12);
        Assert.Equal(0, SettledState(WindOnly, [Center], new Weather(90, 0, 1))[FieldScoreColumn]);
    }

    [Fact]
    public void Wellbeing_halves_old_scores_every_five_steps_while_the_accumulated_score_keeps_them()
    {
        var penguin = Create(NeighborsOnly);
        var state = State([Center], new Weather(90, 0, 1));
        var values = new double[penguin.StateColumns.Count];
        for (var step = 0; step < 5; step++)
        {
            penguin.PrepareStep(new Random(42));
            penguin.GetDesiredMoves(state);
            penguin.Settle(state);
        }

        penguin.WriteState(values);
        var score = values[FieldScoreColumn];
        var decay = Math.Pow(0.5, 1 / 5d);
        var expectedWellbeing = Enumerable.Range(0, 5).Sum(age => Math.Pow(decay, age)) * score;
        Assert.Equal(expectedWellbeing, values[WellbeingColumn], 12);
        Assert.Equal(5 * score, values[AccFieldScoreColumn], 12);
    }

    [Fact]
    public void Stays_when_its_own_field_keeps_it_warm()
    {
        PenguinPosition[] positions = [Center, new(6, 5)];
        var (moves, stage) = Plan(NeighborsOnly, positions, new Weather(90, 0, 0));
        Assert.Equal(PlanningStage.Stay, stage);
        Assert.Equal([Center], moves);
    }

    [Fact]
    public void Stays_when_boxed_in_even_if_cold()
    {
        PenguinPosition[] positions = [Center, .. CellsInRadius(1)];
        var (moves, stage) = Plan(NeighborsOnly, positions, new Weather(90, 0, 1));
        Assert.Equal(PlanningStage.Stay, stage);
        Assert.Equal([Center], moves);
    }

    [Fact]
    public void Steps_to_the_free_neighbor_that_keeps_it_warm()
    {
        var other = new PenguinPosition(7, 5);
        var (moves, stage) = Plan(NeighborsOnly, [Center, other], new Weather(90, 0, 0.05));
        Assert.Equal(PlanningStage.Local, stage);
        Assert.Equal([new PenguinPosition(6, 5), Center], moves);
    }

    [Fact]
    public void Heads_for_a_better_field_in_sight_when_no_neighbor_is_warm()
    {
        var other = new PenguinPosition(8, 5);
        var (moves, stage) = Plan(NeighborsOnly, [Center, other], new Weather(90, 0, 0.05));
        Assert.Equal(PlanningStage.Shelter, stage);
        Assert.Equal(2, moves.Count);
        Assert.Equal(2, _map.Distance(moves[0], other));
        Assert.Equal(Center, moves[1]);
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(0, 1)]
    public void In_a_cold_crowd_walks_downwind_or_stays_without_wind(double wind, int wishCount)
    {
        PenguinPosition[] positions = [Center, .. CellsInRadius(1)[..2], .. CellsInRadius(2)[6..12]];
        var (moves, stage) = Plan(NeighborsOnly, positions, new Weather(90, wind, 2));
        Assert.Equal(PlanningStage.EdgeFollowing, stage);
        Assert.Equal(wishCount, moves.Count);
        Assert.Equal(Center, moves[^1]);
    }

    [Fact]
    public void Explores_every_neighbor_when_alone_and_cold()
    {
        var (moves, stage) = Plan(NeighborsOnly, [Center], new Weather(90, 0, 1));
        Assert.Equal(PlanningStage.Exploring, stage);
        Assert.Equal(7, moves.Count);
        Assert.Equal(Center, moves[^1]);
    }

    private static int CountSocialBirds(ISimulationStep frame)
    {
        return frame.Positions.Count(cell => frame.Positions.Any(other => frame.Map.Distance(cell, other) == 1));
    }

    private static IPenguin Create(HuddleHyperparameters hyperparameters)
    {
        return new PenguinFactory().Create(PenguinKind.Final, 1, hyperparameters);
    }

    /// <summary>Returns the cells within <paramref name="radius"/> of <see cref="Center"/>, nearest ring first.</summary>
    private PenguinPosition[] CellsInRadius(ushort radius)
    {
        var cells = new PenguinPosition[_map.CountCellsInRadius(radius)];
        var count = _map.GetCellsInRadius(Center, radius, cells);
        return cells[..count];
    }

    /// <summary>A snapshot in which penguin 1 stands on the first position and all positions are occupied.</summary>
    private StepState State(PenguinPosition[] positions, Weather weather)
    {
        return new StepState(_map, positions, positions.ToHashSet(), weather);
    }

    /// <summary>Lets a fresh penguin settle once on the first position and returns its logged state.</summary>
    private double[] SettledState(HuddleHyperparameters hyperparameters, PenguinPosition[] positions, Weather weather)
    {
        var penguin = Create(hyperparameters);
        penguin.Settle(State(positions, weather));
        var values = new double[penguin.StateColumns.Count];
        penguin.WriteState(values);
        return values;
    }

    /// <summary>Lets a fresh penguin on the first position plan one step and returns its wishes and stage.</summary>
    private (IReadOnlyList<PenguinPosition> Moves, PlanningStage Stage) Plan(HuddleHyperparameters hyperparameters,
        PenguinPosition[] positions, Weather weather)
    {
        var penguin = Create(hyperparameters);
        penguin.PrepareStep(new Random(42));
        var moves = penguin.GetDesiredMoves(State(positions, weather));
        var values = new double[penguin.StateColumns.Count];
        penguin.WriteState(values);
        return (moves, (PlanningStage)(int)values[StageColumn]);
    }
}
