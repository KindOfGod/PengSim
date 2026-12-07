using System.Globalization;
using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Logger;
using PengSim.BL.Model.Penguins;

namespace PengSim.UI.Session;

/// <summary>Reproducible thermal run configuration and terminal output options.</summary>
internal sealed record ThermalRunOptions(
    ISimulationParameters Parameters, LoggingKind Logging, int LogInterval, bool Headless)
{
    public const string Usage = """
        PengSim                       Open the interactive menu
        PengSim --thermal [options]   Run a thermal colony and open playback in a terminal

        --ancel-2008                  Incubation case: 3160 birds, side 211, margin 121,
                                      -18.6 C, 7.1 m/s from 150 degrees, 120 ticks, horizon 5
        --margin N                    Empty outer rings at placement only (default 0)
        --headless                    Print summary metrics without opening playback
        --csv                         Write per-penguin state to logs/csv
        --log-interval N              Log every N ticks, including initial and final frames
        --seed N                      Reproducible seed, 0 to 65535 (default 42)
        --steps N                     Number of one-minute ticks (default 80)
        --side N                      Equal hexagon side lengths (default 16)
        --penguins N                  Initial population (default 96)
        --temperature C               Ambient temperature, Celsius (default -25)
        --wind MPS                    Ambient wind speed, m/s (default 5)
        --direction DEG               Wind origin, clockwise from north (default 270)
        --horizon N                   Forecast N ticks, moving once (default 1)
        --radius N                    Radius in hex steps for the social search (default 30)
        --stagnation N                Stagnant ticks before exploration (default 5)
        --random-steps N              Length of an exploration burst (default 1)
        """;

    public static ThermalRunOptions Parse(string[] args)
    {
        if (args.Length == 0 || args[0] != "--thermal")
        {
            throw new ArgumentException("Expected --thermal. Use --help for options.");
        }

        var parameters = new SimulationParameters
        {
            SideA = 16,
            SideB = 16,
            SideC = 16,
            PenguinPopulation = 96,
            PenguinDistribution = PenguinDistribution.Uniform,
            PenguinKind = PenguinKind.Thermal,
            Seed = 42,
            SimulatedSteps = 80,
            WindDirection = new ConstantFunction(27_000),
            WindSpeed = new ConstantFunction(500),
            Temperature = new ConstantFunction(-2_500),
        };
        var rules = parameters.ThermalRules;
        if (args.Contains("--ancel-2008", StringComparer.Ordinal))
        {
            parameters = parameters with
            {
                SideA = 211,
                SideB = 211,
                SideC = 211,
                InitialMargin = 121,
                PenguinPopulation = 3160,
                SimulatedSteps = 120,
                Temperature = new ConstantFunction(-1860),
                WindSpeed = new ConstantFunction(710),
                WindDirection = new ConstantFunction(15000),
            };
            rules = rules with { Horizon = 5 };
        }
        var headless = false;
        var logging = LoggingKind.None;
        var logInterval = 1;
        for (var index = 1; index < args.Length; index++)
        {
            var option = args[index];
            switch (option)
            {
                case "--ancel-2008":
                    break;
                case "--margin":
                    parameters = parameters with { InitialMargin = Read<ushort>(args, ref index) };
                    break;
                case "--headless":
                    headless = true;
                    break;
                case "--csv":
                    logging = LoggingKind.Csv;
                    break;
                case "--log-interval":
                    logInterval = Read<int>(args, ref index);
                    ArgumentOutOfRangeException.ThrowIfLessThan(logInterval, 1);
                    break;
                case "--seed":
                    parameters = parameters with { Seed = Read<ushort>(args, ref index) };
                    break;
                case "--steps":
                    parameters = parameters with { SimulatedSteps = Read<int>(args, ref index) };
                    break;
                case "--side":
                    var side = Read<ushort>(args, ref index);
                    parameters = parameters with { SideA = side, SideB = side, SideC = side };
                    break;
                case "--penguins":
                    parameters = parameters with { PenguinPopulation = Read<ushort>(args, ref index) };
                    break;
                case "--temperature":
                    parameters = parameters with { Temperature = ReadConstant(args, ref index) };
                    break;
                case "--wind":
                    parameters = parameters with { WindSpeed = ReadConstant(args, ref index) };
                    break;
                case "--direction":
                    parameters = parameters with { WindDirection = ReadConstant(args, ref index) };
                    break;
                case "--horizon":
                    rules = rules with { Horizon = Read<int>(args, ref index) };
                    break;
                case "--radius":
                    rules = rules with { SearchRadius = Read<int>(args, ref index) };
                    break;
                case "--stagnation":
                    rules = rules with { StagnationSteps = Read<int>(args, ref index) };
                    break;
                case "--random-steps":
                    rules = rules with { RandomSteps = Read<int>(args, ref index) };
                    break;
                default:
                    throw new ArgumentException($"Unknown option '{option}'. Use --help for options.");
            }
        }

        return new ThermalRunOptions(parameters with { ThermalRules = rules }, logging, logInterval, headless);
    }

    private static T Read<T>(string[] args, ref int index) where T : struct, IParsable<T>
    {
        var option = args[index++];
        if (index >= args.Length || !T.TryParse(args[index], CultureInfo.InvariantCulture, out var value))
        {
            throw new ArgumentException($"Expected a numeric value after {option}.");
        }

        return value;
    }

    private static IEnvironmentFunction ReadConstant(string[] args, ref int index)
    {
        var option = args[index];
        var hundredths = Read<decimal>(args, ref index) * 100m;
        if (hundredths != decimal.Truncate(hundredths))
        {
            throw new ArgumentException($"{option} accepts at most two decimal places.");
        }

        return new ConstantFunction(checked((int)hundredths));
    }
}
