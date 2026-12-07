using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Penguins;

namespace PengSim.BL.Tests;

public sealed class ThermalBalanceTests
{
    private static readonly Weather WestWind = new(270, 5, -25);

    [Fact]
    public void Standing_in_the_worked_example_hits_the_metabolic_ceiling()
    {
        var site = ThermalBalance.Site(WestWind, 1, false);
        var minute = ThermalBalance.Advance(ThermalBalance.InitialBody, site, false);

        Assert.Equal(-23.349333, site.AirCelsius, 6);
        Assert.Equal(77.994135, minute.LossWatts, 6);
        Assert.Equal(101.258024, minute.DesiredWatts, 6);
        Assert.Equal(100.0, minute.MetabolicWatts);
        Assert.Equal(0.0, minute.WalkJoules);
        Assert.Equal(6000.0, minute.EnergyJoules);
        Assert.Equal(36.415765396, minute.Body.CoreCelsius, 9);
    }

    [Fact]
    public void West_step_reproduces_the_documented_si_energy_and_temperature_accounts()
    {
        var body = ThermalBalance.InitialBody;
        var site = ThermalBalance.Site(WestWind, 4, true);
        var minute = ThermalBalance.Advance(body, site, true);

        Assert.Equal(-18.397333, site.AirCelsius, 6);
        Assert.Equal(1.25, site.WindMetersPerSecond);
        Assert.Equal(85.2, minute.WalkJoules, 8);
        Assert.Equal(59.252199, minute.LossWatts, 6);
        Assert.Equal(81.380088, minute.MetabolicWatts, 6);
        Assert.Equal(4968.005265, minute.EnergyJoules, 6);
        Assert.Equal(36.416666667, minute.Body.CoreCelsius, 9);
        Assert.Equal(24.999805176, minute.Body.MassKg, 9);
        Assert.Equal(60_000_000 - minute.EnergyJoules, minute.Body.ReserveJoules);
        Assert.Equal(20.8539, ThermalBalance.ReferenceProtectionWatts(body, site, WestWind), 4);
    }

    [Fact]
    public void Five_minute_forecast_books_one_walk_and_propagates_the_body_each_minute()
    {
        var site = ThermalBalance.Site(WestWind, 4, true);
        var forecast = ThermalBalance.Forecast(ThermalBalance.InitialBody, site, true, 5);

        Assert.True(forecast.IsAffordable);
        Assert.True(forecast.SurvivedHorizon);
        Assert.Equal(85.2, forecast.WalkJoules, 8);
        Assert.Equal(24_331.002820, forecast.EnergyJoules, 6);
        Assert.Equal(36.477959897, forecast.Body.CoreCelsius, 9);
        Assert.Equal(4968.005265, forecast.First.EnergyJoules, 6);
    }

    [Fact]
    public void Losing_a_neighbor_after_planning_changes_actual_cost_but_keeps_the_walk_single()
    {
        var body = ThermalBalance.InitialBody;
        var plannedSite = ThermalBalance.Site(WestWind, 4, true);
        var finalSite = ThermalBalance.Site(WestWind, 3, false);
        var planned = ThermalBalance.Forecast(body, plannedSite, true, 1);
        var actual = ThermalBalance.Advance(body, finalSite, true);

        Assert.Equal(planned.First.Body.CoreCelsius, actual.Body.CoreCelsius);
        Assert.Equal(5853.052051, actual.EnergyJoules, 6);
        Assert.Equal(planned.WalkJoules, actual.WalkJoules);
    }

    [Fact]
    public void Reserve_can_block_a_move_and_can_limit_even_the_normal_minimum_metabolism()
    {
        var site = ThermalBalance.Site(WestWind, 0, false);
        var body = new BodyState(25, 36.4, 33);
        var step = ThermalBalance.Forecast(body, site, true, 5);
        var stay = ThermalBalance.Forecast(body, site, false, 5);

        Assert.False(step.IsAffordable);
        Assert.Equal(body, step.Body);
        Assert.True(stay.IsAffordable);
        Assert.False(stay.SurvivedHorizon);
        Assert.Equal(33.0 / 60, stay.First.MetabolicWatts);
        Assert.Equal(33.0, stay.EnergyJoules);
        Assert.Equal(0.0, stay.Body.ReserveJoules);
        Assert.True(stay.Body.CoreCelsius < body.CoreCelsius);
    }

    [Fact]
    public void Hot_conditions_can_exceed_the_cooling_ceiling()
    {
        var hotSite = ThermalBalance.Site(new Weather(0, 0, 50), 0, false, 1000);
        var body = new BodyState(25, ThermalBalance.TargetCelsius, 60_000_000);
        var minute = ThermalBalance.Advance(body, hotSite, false);

        Assert.Equal(30.0, minute.MetabolicWatts);
        Assert.Equal(37.5, minute.CoolingWatts);
        Assert.True(minute.Body.CoreCelsius > body.CoreCelsius);
    }
}
