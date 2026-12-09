using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Logger;
using PengSim.BL.Model.Penguins;
using PengSim.BL.Serialization;

namespace PengSim.BL.Tests;

public sealed class ThermalPenguinTests
{
    // A three-cell line. Seed 1 places one bird at each end before the run starts.
    private static readonly SimulationParameters ColdLine = new()
    {
        SideA = 1, SideB = 3, SideC = 1, PenguinPopulation = 2,
        PenguinDistribution = PenguinDistribution.Uniform, PenguinKind = PenguinKind.Thermal,
        Seed = 1, SimulatedSteps = 1,
        WindDirection = new ConstantFunction(15000), WindSpeed = new ConstantFunction(710),
        Temperature = new ConstantFunction(-1860)
    };

    [Fact]
    public void Five_minute_forecast_reproduces_the_worked_25_kg_example_with_one_walking_charge()
    {
        var body = new BodyState(25, 36.4, 60_000_000);
        var site = ThermalBalance.Site(new Weather(270, 5, -25), 4, true);
        var forecast = ThermalBalance.Forecast(body, site, true, 5);

        Assert.Equal(1.25, site.WindMetersPerSecond);
        Assert.Equal(85.2, forecast.First.WalkJoules, 8);
        Assert.Equal(4968.005265, forecast.First.EnergyJoules, 6);
        Assert.Equal(36.416666667, forecast.First.Body.CoreCelsius, 9);
        Assert.Equal(24331.002820, forecast.EnergyJoules, 6);
        Assert.Equal(36.477959897, forecast.Body.CoreCelsius, 9);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Two_birds_seek_the_same_gap_only_when_shelter_pays_and_settle_at_the_resolved_cells(bool cold)
    {
        var parameters = cold ? ColdLine : ColdLine with
        {
            Temperature = new ConstantFunction(1000), WindSpeed = new ConstantFunction(0)
        };
        using var engine = CreateEngine();
        engine.CreateSimulation(parameters, LoggingKind.None, 10);
        var before = engine.Iterations[0].Positions;
        var middle = new PenguinPosition(0, 1);
        Assert.DoesNotContain(middle, before);
        engine.Step();
        var after = engine.Iterations[1].Positions;
        Assert.Equal(cold ? 1 : 0, after.Count(cell => cell == middle));
        Assert.Equal(2, after.Distinct().Count());

        var weather = new Weather(150, cold ? 7.1 : 0, cold ? -18.6 : 10);
        for (var index = 0; index < after.Count; index++)
        {
            var moved = before[index] != after[index];
            var other = after[1 - index];
            var neighbors = cold ? 1 : 0;
            // On this line the bird with smaller R stands upwind in a wind from 150°.
            var site = ThermalBalance.Site(weather, neighbors, cold && other.R < after[index].R);
            var minute = ThermalBalance.Advance(new BodyState(30, 36.9, 60_000_000), site, moved);
            var state = State(engine.Penguins[(ushort)(index + 1)]);
            Assert.Equal((double)neighbors, state["neighbors"]);
            Assert.Equal(site.WindMetersPerSecond, state["cell_wind_m_s"], 10);
            Assert.Equal(moved ? 3d : 1d, state["rule"]);
            Assert.Equal(moved ? 102.24 : 0, state["walk_j"], 8);
            Assert.Equal(minute.EnergyJoules, state["spent_j"], 8);
            Assert.Equal(minute.Body.ReserveJoules, state["reserve_j"], 6);
        }
    }

    [Fact]
    public void Blocked_west_target_prefers_a_sixty_degree_detour_even_when_east_costs_less()
    {
        var parameters = ColdLine with { SideA = 3, SideB = 3, SideC = 3, PenguinPopulation = 9, Seed = 180 };
        using var engine = CreateEngine();
        engine.CreateSimulation(parameters, LoggingKind.None, 1);
        var start = engine.Iterations[0].Positions;
        var northwest = new PenguinPosition(3, 4);
        Assert.Equal(new PenguinPosition(3, 3), start[0]);
        Assert.Contains(new PenguinPosition(2, 3), start); // West, the best site, is occupied.
        Assert.Contains(new PenguinPosition(2, 2), start); // The other 60° detour is occupied.
        Assert.DoesNotContain(northwest, start);
        Assert.DoesNotContain(new PenguinPosition(4, 3), start);

        // West has three neighbors and upwind cover, east two and cover, northwest three but no cover.
        var weather = new Weather(150, 7.1, -18.6);
        var body = new BodyState(30, 36.9, 60_000_000);
        var west = ThermalBalance.Forecast(body, ThermalBalance.Site(weather, 3, true), true, 5);
        var east = ThermalBalance.Forecast(body, ThermalBalance.Site(weather, 2, true), true, 5);
        var detour = ThermalBalance.Forecast(body, ThermalBalance.Site(weather, 3, false), true, 5);
        Assert.Equal(west.CoreError, east.CoreError);
        Assert.Equal(east.CoreError, detour.CoreError);
        Assert.True(west.EnergyJoules < east.EnergyJoules && east.EnergyJoules < detour.EnergyJoules);
        engine.Step();
        Assert.Equal(northwest, engine.Iterations[1].Positions[0]);
        var state = State(engine.Penguins[1]);
        Assert.Equal(2d, state["rule"]);
        Assert.Equal(102.24, state["walk_j"], 8);
    }

    [Fact]
    public void A_reserve_below_the_walking_cost_prevents_moving_and_caps_the_energy_spent()
    {
        var body = new BodyState(25, 36.4, 33);
        var site = ThermalBalance.Site(new Weather(270, 5, -25), 0, false);
        Assert.False(ThermalBalance.Forecast(body, site, true, 5).IsAffordable);
        var stay = ThermalBalance.Advance(body, site, false);
        Assert.Equal(33d, stay.EnergyJoules);
        Assert.Equal(0d, stay.Body.ReserveJoules);
    }

    [Fact]
    public void An_isolated_bird_explores_once_after_five_unchanged_cold_minutes()
    {
        using var engine = CreateEngine();
        engine.CreateSimulation(ColdLine with { PenguinPopulation = 1, SimulatedSteps = 7 }, LoggingKind.None, 1);
        for (var step = 1; step <= 7; step++)
        {
            var previous = engine.Iterations[^1].Positions[0];
            engine.Step();
            Assert.Equal(step == 6, previous != engine.Iterations[^1].Positions[0]);
            Assert.Equal(step == 6 ? 4d : 1d, State(engine.Penguins[1])["rule"]);
        }
    }

    [Fact]
    public void Replaying_the_standard_parameter_code_reproduces_all_frames_and_final_bodies()
    {
        var parameters = ColdLine with { SideA = 8, SideB = 8, SideC = 8, PenguinPopulation = 24, SimulatedSteps = 12 };
        using var first = CreateEngine();
        using var replay = CreateEngine();
        var code = new SimulationParametersCodec(new EnvironmentFunctionFactory()).Encode(parameters);
        first.CreateSimulation(parameters, LoggingKind.None, 1).Exec();
        replay.CreateSimulation(code, LoggingKind.None, 5).Exec();
        Assert.Equal(parameters.SimulatedSteps + 1, replay.Iterations.Count);
        for (var step = 0; step < replay.Iterations.Count; step++)
        {
            var positions = replay.Iterations[step].Positions;
            Assert.Equal(first.Iterations[step].Positions.ToArray(), positions.ToArray());
            Assert.Equal((int)parameters.PenguinPopulation, positions.Distinct().Count());
        }
        foreach (var (id, penguin) in first.Penguins)
        {
            Assert.Equal(State(penguin), State(replay.Penguins[id]));
        }
    }

    private static SimulationEngine CreateEngine()
    {
        return new SimulationEngine(new SimulationParametersCodec(new EnvironmentFunctionFactory()),
            new PenguinFactory(), new PenguinDistributionFactory(), new LoggerFactory());
    }

    private static Dictionary<string, double> State(IPenguin penguin)
    {
        var values = new double[penguin.StateColumns.Count];
        Assert.IsAssignableFrom<Penguin>(penguin).WriteState(values);
        return penguin.StateColumns.Zip(values).ToDictionary(pair => pair.First, pair => pair.Second);
    }
}
