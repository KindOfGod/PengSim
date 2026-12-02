using System.Numerics;
using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Logger;
using PengSim.BL.Model.Parameters;
using PengSim.BL.Model.Penguins;

namespace PengSim.UI.Session;

/// <inheritdoc />
/// <remarks>
/// Each prompt shows its allowed range and repeats until the input is within it.
/// Ranges that depend on earlier answers, such as side C and the population, are
/// computed from those answers.
/// Wind direction, wind speed, and temperature are each asked as a function of the step,
/// one field each, through <see cref="IEnvironmentFunctionForm"/>.
/// The penguin kind is asked by number or name, such as "0" or "centerapproaching".
/// The last field asks how the run is logged and, with a log, every how many steps; both are returned next
/// to the parameters, not inside them.
/// Only the uniform distribution exists, so the form does not ask for it.
/// The placement seed is chosen at random; the parameter code shown in the
/// analysis view keeps it, so a run can still be reproduced.
/// </remarks>
/// <param name="environmentFunctionForm">Asks for the function of each environment variable.</param>
internal sealed class SimulationParameterForm(IEnvironmentFunctionForm environmentFunctionForm)
    : ISimulationParameterForm
{
    private const string Title = "Simulation from parameters";
    private const int FieldCount = 10;

    // The largest coordinates are A + C - 2 and B + C - 2, and both must fit in a ushort.
    private const int MaxSideSum = ushort.MaxValue + 2;

    private static readonly EnvironmentQuantity WindDirection = new("Wind direction", "°");
    private static readonly EnvironmentQuantity WindSpeed = new("Wind speed", "m/s");
    private static readonly EnvironmentQuantity Temperature = new("Temperature", "°C");

    /// <inheritdoc />
    /// <remarks>Every prompt shows the answers given so far, one line per field.</remarks>
    public (ISimulationParameters Parameters, LoggingKind LoggingKind, int LogInterval)? Read(ISessionScreen screen)
    {
        var entered = new List<string>();
        if (AskCount(screen, entered, 1, "Maps top and bottom length", ushort.MaxValue) is not { } sideA
            || AskCount(screen, entered, 2, "Maps falling diagonal length", ushort.MaxValue) is not { } sideB
            || AskCount(screen, entered, 3, "Maps rising diagonal length", MaxSideC(sideA, sideB)) is not { } sideC)
        {
            return null;
        }

        IHexMap map = new HexMap(sideA, sideB, sideC);
        var maxPopulation = (ushort)Math.Min(ushort.MaxValue, map.CellCount);

        if (AskCount(screen, entered, 4, "Number of penguins", maxPopulation) is not { } population
            || AskPenguinKind(screen, entered, 5) is not { } penguinKind
            || AskCount(screen, entered, 6, "Steps to simulate", ISimulationParameters.MaxSimulatedSteps) is not { } steps
            || ReadEnvironment(screen, entered, 7, WindDirection, steps) is not { } windDirection
            || ReadEnvironment(screen, entered, 8, WindSpeed, steps) is not { } windSpeed
            || ReadEnvironment(screen, entered, 9, Temperature, steps) is not { } temperature
            || FormPrompt.AskLogging(screen, FieldTitle(10), entered, steps) is not (var loggingKind, var logInterval))
        {
            return null;
        }

        var parameters = new SimulationParameters
        {
            SideA = sideA,
            SideB = sideB,
            SideC = sideC,
            PenguinPopulation = population,
            PenguinDistribution = PenguinDistribution.Uniform,
            PenguinKind = penguinKind,
            Seed = (ushort)Random.Shared.Next(ushort.MaxValue + 1),
            SimulatedSteps = steps,
            WindDirection = windDirection,
            WindSpeed = windSpeed,
            Temperature = temperature,
        };
        return (parameters, loggingKind, logInterval);
    }

    /// <summary>Returns the largest side C that keeps both coordinate limits for the given A and B.</summary>
    private static ushort MaxSideC(ushort sideA, ushort sideB)
    {
        return (ushort)Math.Min(ushort.MaxValue, MaxSideSum - Math.Max(sideA, sideB));
    }

    /// <summary>
    /// Asks for a whole number from 1 to <paramref name="max"/> as field <paramref name="fieldNumber"/>
    /// and adds the answer to <paramref name="entered"/>.
    /// </summary>
    private static T? AskCount<T>(ISessionScreen screen, List<string> entered, int fieldNumber, string label, T max)
        where T : struct, INumber<T>
    {
        var value = FormPrompt.AskCount(screen, FieldTitle(fieldNumber), entered, label, T.One, max);
        if (value is { } answer)
        {
            entered.Add($"{label}: {answer}");
        }

        return value;
    }

    /// <summary>
    /// Asks for the penguin kind as field <paramref name="fieldNumber"/>, by number or name, and adds the
    /// answer to <paramref name="entered"/>. The choices are listed from <see cref="PenguinKind"/>, so a new
    /// kind appears without changing the form.
    /// </summary>
    private static PenguinKind? AskPenguinKind(ISessionScreen screen, List<string> entered, int fieldNumber)
    {
        var choices = string.Join(", ", Enum.GetValues<PenguinKind>().Select(kind => $"{(int)kind} {kind}"));
        var kind = FormPrompt.AskParsed(screen, FieldTitle(fieldNumber), entered, $"Penguin kind: {choices}",
            ParsePenguinKind, "Enter the number or name of a listed penguin kind.");
        if (kind is { } answer)
        {
            entered.Add($"Penguin kind: {answer}");
        }

        return kind;
    }

    /// <summary>
    /// Asks for the function of <paramref name="quantity"/> as field <paramref name="fieldNumber"/>
    /// and adds its summary to <paramref name="entered"/>.
    /// </summary>
    private IEnvironmentFunction? ReadEnvironment(
        ISessionScreen screen, List<string> entered, int fieldNumber, EnvironmentQuantity quantity, int simulatedSteps)
    {
        var function = environmentFunctionForm.Read(screen, FieldTitle(fieldNumber), quantity, simulatedSteps, entered);
        if (function is not null)
        {
            entered.Add(environmentFunctionForm.Describe(quantity, function));
        }

        return function;
    }

    /// <summary>Parses a penguin kind by number or name, ignoring case, or returns null for an unknown kind.</summary>
    private static PenguinKind? ParsePenguinKind(string input)
    {
        if (Enum.TryParse<PenguinKind>(input, ignoreCase: true, out var kind) && Enum.IsDefined(kind))
        {
            return kind;
        }

        return null;
    }

    /// <summary>Returns the prompt title with the field's position, such as "(7/9)".</summary>
    private static string FieldTitle(int fieldNumber)
    {
        return $"{Title} ({fieldNumber}/{FieldCount})";
    }
}
