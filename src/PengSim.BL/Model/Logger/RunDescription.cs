using PengSim.BL.Contracts;
using PengSim.BL.Model.Penguins;

namespace PengSim.BL.Model.Logger;

/// <summary>What a log folder records about its run in <c>replay.txt</c>.</summary>
/// <param name="ParameterCode">The code that replays the run.</param>
/// <param name="Parameters">The run's parameters, decoded from the code.</param>
/// <param name="LogInterval">Every how many steps the run is logged. It is not part of the code.</param>
public sealed record RunDescription(string ParameterCode, ISimulationParameters Parameters, int LogInterval)
{
    /// <summary>
    /// Formats the run as <c>key: value</c> lines, starting with the code. Hyperparameters appear only for kinds
    /// that use them.
    /// </summary>
    public IReadOnlyList<string> ToLines()
    {
        var parameters = Parameters;
        var lines = new List<string>
        {
            $"code: {ParameterCode}",
            $"kind: {parameters.PenguinKind}",
        };
        if (parameters.PenguinKind.UsesHyperparameters())
        {
            lines.Add($"hyperparameters: {FormatHyperparameters(parameters)}");
        }

        lines.Add("weather: wind and cold factors 0-2, normal 1");
        lines.Add($"seed: {parameters.Seed}");
        lines.Add($"steps: {parameters.SimulatedSteps}");
        lines.Add($"log_interval: {LogInterval}");
        lines.Add($"map: {parameters.SideA} {parameters.SideB} {parameters.SideC}");
        lines.Add($"penguins: {parameters.PenguinPopulation}");
        lines.Add($"distribution: {parameters.PenguinDistribution}");
        return lines;
    }

    /// <summary>Writes the kind's hyperparameters as <c>name=value</c> pairs, such as <c>neighbor_weight=2 wind_weight=1</c>.</summary>
    private static string FormatHyperparameters(ISimulationParameters parameters)
    {
        var values = parameters.Hyperparameters.ToList();
        var pairs = HuddleHyperparameters.Names
            .Take(parameters.PenguinKind.HyperparameterCount())
            .Select((name, index) => $"{name}={values[index]}");
        return string.Join(' ', pairs);
    }
}
