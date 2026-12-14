using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;

namespace PengSim.BL.Tests;

public sealed class WeatherProviderTests
{
    private static readonly IEnvironmentFunction Calm = new ConstantFunction(0);

    [Theory]
    [InlineData(-9000, 270)]
    [InlineData(36000, 0)]
    [InlineData(45000, 90)]
    [InlineData(-72000, 0)]
    [InlineData(72500, 5)]
    [InlineData(27150, 271.5)]
    [InlineData(35999, 359.99)]
    [InlineData(-1, 359.99)]
    public void Wind_direction_is_wrapped_into_a_full_turn(int directionHundredths, double expectedDegrees)
    {
        IWeatherProvider provider = new WeatherProvider(new ConstantFunction(directionHundredths), Calm, Calm);

        var weather = provider.GetWeather(0);

        Assert.Equal(expectedDegrees, weather.WindDirectionDegrees, 1e-9);
    }

    [Fact]
    public void Wind_direction_stays_below_a_full_turn_for_tiny_negative_angles()
    {
        // At step 2 the sine is sin(π), which is about 1.2e-16 instead of 0, so the angle is a tiny negative number.
        IWeatherProvider provider = new WeatherProvider(new SineFunction(0, -1, 4, 0), Calm, Calm);

        var direction = provider.GetWeather(2).WindDirectionDegrees;

        Assert.InRange(direction, 0, 360);
        Assert.NotEqual(360, direction);
    }

    [Theory]
    [InlineData(0.00001)]
    [InlineData(1.1)]
    [InlineData(271.5)]
    [InlineData(359.99999)]
    public void Wind_direction_within_a_full_turn_is_kept_exactly(double degrees)
    {
        IWeatherProvider provider = new WeatherProvider(new FixedValue(degrees), Calm, Calm);

        var direction = provider.GetWeather(0).WindDirectionDegrees;

        Assert.Equal(BitConverter.DoubleToInt64Bits(degrees), BitConverter.DoubleToInt64Bits(direction));
    }

    [Theory]
    [InlineData(-0.00001, 359.99999)]
    [InlineData(-1e-10, 359.9999999999)]
    [InlineData(-0.01, 359.99)]
    public void Small_negative_wind_direction_is_not_rounded_to_zero(double degrees, double expected)
    {
        IWeatherProvider provider = new WeatherProvider(new FixedValue(degrees), Calm, Calm);

        var direction = provider.GetWeather(0).WindDirectionDegrees;

        Assert.Equal(expected, direction, 1e-12);
    }

    [Theory]
    [InlineData(-1e-15)]
    [InlineData(-1e-20)]
    public void Wind_direction_closer_to_zero_than_double_precision_at_360_becomes_zero(double degrees)
    {
        IWeatherProvider provider = new WeatherProvider(new FixedValue(degrees), Calm, Calm);

        Assert.Equal(0, provider.GetWeather(0).WindDirectionDegrees);
    }

    [Fact]
    public void Wind_speed_and_temperature_are_passed_through()
    {
        IWeatherProvider provider = new WeatherProvider(
            Calm, new ConstantFunction(1225), new ConstantFunction(-3780));

        var weather = provider.GetWeather(0);

        Assert.Equal(12.25, weather.WindSpeedMetersPerSecond, 1e-9);
        Assert.Equal(-37.8, weather.TemperatureCelsius, 1e-9);
    }

    [Theory]
    [InlineData(19.5, -23.3, 1, 1)]
    [InlineData(0, 0, 0, 0)]
    [InlineData(19.5, -10, 1, 0)]
    [InlineData(39, -36.6, 2, 2)]
    [InlineData(9.75, -16.65, 0.5, 0.5)]
    [InlineData(5, 15, 0.26, 0)]
    [InlineData(120, -90, 6.15, 6.02)]
    public void Weather_derives_hundredth_factors_from_real_units(
        double windSpeed, double temperature, double expectedWind, double expectedCold)
    {
        var weather = new Weather(0, windSpeed, temperature);

        Assert.Equal(expectedWind, weather.WindStrength, 1e-9);
        Assert.Equal(expectedCold, weather.ColdStrength, 1e-9);
    }

    [Theory]
    [InlineData(-0.01, 0)]
    [InlineData(120.01, 0)]
    [InlineData(0, -90.01)]
    [InlineData(0, 60.01)]
    [InlineData(double.NaN, 0)]
    public void Weather_rejects_values_outside_the_accepted_ranges(double windSpeed, double temperature)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Weather(0, windSpeed, temperature));
    }

    [Theory]
    [InlineData(0, -5)]
    [InlineData(6, -2)]
    [InlineData(18, -8)]
    [InlineData(30, -2)]
    public void Weather_is_evaluated_at_the_given_step(int step, double expectedCelsius)
    {
        IWeatherProvider provider = new WeatherProvider(Calm, Calm, new SineFunction(-500, 300, 24, 0));

        var weather = provider.GetWeather(step);

        Assert.Equal(expectedCelsius, weather.TemperatureCelsius, 1e-9);
    }

    [Fact]
    public void The_same_step_always_returns_the_same_weather()
    {
        IWeatherProvider provider = new WeatherProvider(
            new LinearFunction(0, 36000, 7), new SineFunction(1000, 500, 13, 3), new StepFunction(-500, -2000, 100));

        Assert.Equal(provider.GetWeather(123), provider.GetWeather(123));
    }

    /// <summary>Returns any double, including values finer than the hundredths a replay code can hold.</summary>
    private sealed class FixedValue(double value) : IEnvironmentFunction
    {
        public EnvironmentFunctionKind Kind => EnvironmentFunctionKind.Constant;

        public IReadOnlyList<int> Coefficients => [];

        public double Evaluate(int step)
        {
            return value;
        }
    }
}
