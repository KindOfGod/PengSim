using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Penguins;

namespace PengSim.BL.Tests;

public sealed class ThermalMovementTests
{
    private static readonly Weather WestWind = new(270, 5, -25);
    private static readonly IHexMap Map = new HexMap(25, 25, 25);

    [Fact]
    public void West_step_matches_document_and_only_the_final_occupancy_is_settled()
    {
        var current = new PenguinPosition(8, 8);
        HashSet<PenguinPosition> occupied = [current, new(7, 9), new(8, 9), new(6, 8), new(6, 7)];
        var penguin = new ThermalPenguin(1, ThermalBalance.InitialBody);
        penguin.InitializeSite(Map, current, occupied, WestWind);
        Assert.Equal(5d, State(penguin, "cell_wind_m_s"));
        Assert.Equal(1d, State(penguin, "neighbors"));
        Assert.Equal(0d, State(penguin, "spent_j"));
        Assert.Equal(0d, State(penguin, "stagnant_ticks"));
        var next = penguin.ChooseMove(Map, current, occupied, WestWind, new(), new Random(2));
        Assert.Equal(new PenguinPosition(7, 8), next);
        var predicted = State(penguin, "forecast_spent_j");
        Assert.Equal(4968.01, predicted, 2);
        Assert.Equal(1d, State(penguin, "rule"));

        occupied.Remove(current);
        occupied.Remove(new PenguinPosition(6, 8));
        occupied.Add(next);
        penguin.Settle(Map, current, next, occupied, WestWind);
        Assert.Equal(3d, State(penguin, "neighbors"));
        Assert.Equal(5d, State(penguin, "cell_wind_m_s"));
        Assert.Equal(85.2, State(penguin, "walk_j"), 8);
        Assert.InRange(State(penguin, "spent_j"), 5852.0, 5854.0);
        Assert.Equal(predicted, State(penguin, "forecast_spent_j"));
    }

    [Fact]
    public void Occupied_west_ideal_uses_one_of_two_free_directions_sixty_degrees_from_west()
    {
        var current = new PenguinPosition(6, 6);
        HashSet<PenguinPosition> occupied = [current, new(5, 6), new(4, 6), new(4, 5), new(5, 7), new(4, 7)];
        var penguin = new ThermalPenguin(1);
        var next = penguin.ChooseMove(Map, current, occupied, WestWind, new(), new Random(5));
        Assert.Contains(next, new PenguinPosition[] { new(6, 7), new(5, 5) });
        Assert.DoesNotContain(next, occupied);
        Assert.Equal(2d, State(penguin, "rule"));
    }

    [Fact]
    public void Flat_options_follow_the_largest_visible_direction_inside_radius()
    {
        var current = new PenguinPosition(12, 12);
        HashSet<PenguinPosition> occupied = [current, new(16, 12), new(16, 13), new(8, 12)];
        var penguin = new ThermalPenguin(1);
        var settings = new ThermalRuleSettings(SearchRadius: 4);
        var next = penguin.ChooseMove(Map, current, occupied, WestWind, settings, new Random(7));
        Assert.Equal(new PenguinPosition(13, 12), next);
        Assert.Equal(3d, State(penguin, "rule"));
        var outOfRange = settings with { SearchRadius = 3 };
        Assert.Equal(current, penguin.ChooseMove(Map, current, occupied, WestWind, outOfRange, new Random(7)));
        Assert.Equal(current, penguin.ChooseMove(Map, current, occupied, WestWind,
            settings with { SearchRadius = 0 }, new Random(7)));
        Assert.Equal(1d, State(penguin, "rule"));
    }

    [Fact]
    public void Two_stagnant_cold_minutes_release_exactly_two_seeded_random_moves()
    {
        var current = new PenguinPosition(12, 12);
        HashSet<PenguinPosition> occupied = [current];
        var penguin = new ThermalPenguin(1);
        var settings = new ThermalRuleSettings(StagnationSteps: 2, RandomSteps: 2);
        var random = new Random(9);
        for (var tick = 0; tick < 5; tick++)
        {
            var next = penguin.ChooseMove(Map, current, occupied, WestWind, settings, random);
            var expectedRandom = tick is 2 or 3;
            Assert.Equal(expectedRandom, current != next);
            Assert.Equal(expectedRandom ? 4d : 1d, State(penguin, "rule"));
            occupied.Remove(current);
            occupied.Add(next);
            penguin.Settle(Map, current, next, occupied, WestWind);
            current = next;
        }
    }

    [Fact]
    public void Unaffordable_walk_and_complete_enclosure_both_allow_staying()
    {
        var current = new PenguinPosition(12, 12);
        var penguin = new ThermalPenguin(1, new BodyState(25, 36.4, 1));
        HashSet<PenguinPosition> occupied = [current, new(15, 12)];
        Assert.Equal(current, penguin.ChooseMove(Map, current, occupied, WestWind, new(), new Random(11)));
        penguin.Settle(Map, current, current, occupied, WestWind);
        Assert.True(penguin.IsExhausted);
        Assert.Equal(0d, State(penguin, "walk_j"));
        var neighbors = new PenguinPosition[6];
        Map.GetNeighbors(current, neighbors);
        occupied.UnionWith(neighbors);
        var full = new ThermalPenguin(1);
        Assert.Equal(current, full.ChooseMove(Map, current, occupied, WestWind, new(), new Random(11)));
    }

    private static double State(ThermalPenguin penguin, string name)
    {
        var values = new double[penguin.StateColumns.Count];
        penguin.WriteState(values);
        return values[penguin.StateColumns.ToList().IndexOf(name)];
    }
}
