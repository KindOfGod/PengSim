using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Penguins;

namespace PengSim.BL.Tests;

public sealed class SimulationParametersTests
{
    private const int CellsOfHexWithSideThree = 19;

    private static readonly SimulationParameters ValidParameters = new()
    {
        SideA = 3,
        SideB = 3,
        SideC = 3,
        PenguinPopulation = 5,
        PenguinDistribution = PenguinDistribution.Uniform,
        PenguinKind = PenguinKind.CenterApproaching,
        Seed = 1,
        SimulatedSteps = 10,
        WindDirection = new ConstantFunction(9000),
        WindSpeed = new ConstantFunction(300),
        Temperature = new ConstantFunction(-1500),
    };

    public static TheoryData<SimulationParameters> InvalidParameters =>
    [
        ValidParameters with { SideA = 0 },
        ValidParameters with { SideB = 0 },
        ValidParameters with { SideC = 0 },
        ValidParameters with { SideA = ushort.MaxValue, SideC = 3 },
        ValidParameters with { PenguinPopulation = 0 },
        ValidParameters with { PenguinPopulation = CellsOfHexWithSideThree + 1 },
        ValidParameters with { PenguinDistribution = (PenguinDistribution)255 },
        ValidParameters with { PenguinKind = (PenguinKind)255 },
        ValidParameters with { InitialMargin = 1 },
        ValidParameters with { PenguinKind = PenguinKind.Thermal, InitialMargin = 1, SideA = 1 },
        ValidParameters with { PenguinKind = PenguinKind.Thermal, InitialMargin = 2, SideB = 2 },
        ValidParameters with { PenguinKind = PenguinKind.Thermal, InitialMargin = 3, SideC = 2 },
        ValidParameters with { PenguinKind = PenguinKind.Thermal, InitialMargin = 1, PenguinPopulation = 8 },
        ValidParameters with { SimulatedSteps = 0 },
        ValidParameters with { SimulatedSteps = ISimulationParameters.MaxSimulatedSteps + 1 },
        ValidParameters with { SimulatedSteps = int.MaxValue },
        ValidParameters with { WindSpeed = new ConstantFunction(-1) },
        ValidParameters with { WindSpeed = new ConstantFunction(12001) },
        ValidParameters with { Temperature = new ConstantFunction(-9001) },
        ValidParameters with { Temperature = new ConstantFunction(6001) },
        // Dips to -0.50 m/s at step 3 only.
        ValidParameters with { WindSpeed = new SineFunction(0, 50, 4, 0) },
        // Reaches 121.00 m/s at the last step, 10.
        ValidParameters with { WindSpeed = new LinearFunction(0, 12100, 10) },
        // Switches to -91.00 °C at the last step, 10.
        ValidParameters with { Temperature = new StepFunction(0, -9100, 10) },
    ];

    public static TheoryData<SimulationParameters> BoundaryParameters =>
    [
        ValidParameters with { PenguinKind = PenguinKind.Thermal, InitialMargin = 2, PenguinPopulation = 1 },
        ValidParameters with { PenguinKind = PenguinKind.Thermal, InitialMargin = 1, PenguinPopulation = 7 },
        ValidParameters with { PenguinKind = PenguinKind.Thermal, InitialMargin = 0, PenguinPopulation = CellsOfHexWithSideThree },
        ValidParameters with { WindSpeed = new ConstantFunction(0) },
        ValidParameters with { WindSpeed = new ConstantFunction(12000) },
        ValidParameters with { Temperature = new ConstantFunction(-9000) },
        ValidParameters with { Temperature = new ConstantFunction(6000) },
        ValidParameters with { Temperature = new SineFunction(-1500, 7500, 4, 0) },
    ];

    [Fact]
    public void Validate_accepts_valid_parameters()
    {
        ValidParameters.Validate();
    }

    [Fact]
    public void Validate_accepts_a_population_that_fills_every_cell()
    {
        var parameters = ValidParameters with { PenguinPopulation = CellsOfHexWithSideThree };

        parameters.Validate();
    }

    [Theory]
    [MemberData(nameof(InvalidParameters))]
    public void Validate_rejects_invalid_parameters(SimulationParameters parameters)
    {
        Assert.ThrowsAny<ArgumentException>(parameters.Validate);
    }

    [Theory]
    [MemberData(nameof(BoundaryParameters))]
    public void Validate_accepts_values_on_the_range_boundaries(SimulationParameters parameters)
    {
        parameters.Validate();
    }

    [Fact]
    public void Validate_ignores_values_after_the_last_step()
    {
        var parameters = ValidParameters with { Temperature = new StepFunction(0, -9100, 11) };

        parameters.Validate();
    }

    [Theory]
    [InlineData(-3_600_000)]
    [InlineData(100_000)]
    public void Validate_accepts_any_wind_direction(int directionHundredths)
    {
        var parameters = ValidParameters with { WindDirection = new ConstantFunction(directionHundredths) };

        parameters.Validate();
    }
}
