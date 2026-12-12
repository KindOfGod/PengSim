using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Penguins;
using PengSim.Web.Contracts;

namespace PengSim.Web.Model;

/// <inheritdoc />
/// <param name="codec">Decodes and encodes the codes.</param>
/// <param name="factory">Builds environment functions from the edited coefficients.</param>
internal sealed class CodeEditor(ISimulationParametersCodec codec, IEnvironmentFunctionFactory factory) : ICodeEditor
{
    /// <summary>How many stored units make one unit of an environment value, the inverse of the value scale.</summary>
    private static readonly decimal StoredUnitsPerValue = (decimal)Math.Round(1 / IEnvironmentFunction.ValueScale);

    /// <inheritdoc />
    public ParameterForm Decode(string code)
    {
        var parameters = codec.Decode(code.Trim());
        return new ParameterForm(
            parameters.SideA,
            parameters.SideB,
            parameters.SideC,
            parameters.PenguinPopulation,
            parameters.PenguinDistribution,
            parameters.PenguinKind,
            parameters.Hyperparameters.ToList().Take(parameters.PenguinKind.HyperparameterCount()).ToArray(),
            parameters.Seed,
            parameters.SimulatedSteps,
            ToForm(parameters.WindDirection),
            ToForm(parameters.WindSpeed),
            ToForm(parameters.Temperature));
    }

    /// <inheritdoc />
    public string Encode(ParameterForm form)
    {
        var allowed = form.Kind.HyperparameterCount();
        if (form.Hyperparameters.Length > allowed)
        {
            throw new ArgumentException($"{form.Kind} takes at most {allowed} hyperparameter(s).", nameof(form));
        }

        var parameters = new SimulationParameters
        {
            SideA = form.SideA,
            SideB = form.SideB,
            SideC = form.SideC,
            PenguinPopulation = form.Penguins,
            PenguinDistribution = form.Distribution,
            PenguinKind = form.Kind,
            Hyperparameters = form.Kind.DefaultHyperparameters().WithLeading(form.Hyperparameters),
            Seed = form.Seed,
            SimulatedSteps = form.Steps,
            WindDirection = ToFunction(form.WindDirection, "wind direction"),
            WindSpeed = ToFunction(form.WindSpeed, "wind speed"),
            Temperature = ToFunction(form.Temperature, "temperature"),
        };
        parameters.Validate();
        return codec.Encode(parameters);
    }

    private IEnvironmentFunction ToFunction(EnvironmentForm form, string name)
    {
        var infos = EnvironmentCoefficients.ByKind[form.Kind];
        if (form.Coefficients.Length != infos.Count)
        {
            throw new ArgumentException($"The {name} needs {infos.Count} coefficient(s), not {form.Coefficients.Length}.");
        }

        var stored = form.Coefficients.Select((value, index) => ToStoredUnits(value, infos[index], name)).ToArray();
        return factory.Create(form.Kind, stored);
    }

    private static EnvironmentForm ToForm(IEnvironmentFunction function)
    {
        var infos = EnvironmentCoefficients.ByKind[function.Kind];
        var coefficients = infos
            .Select((info, index) => index < function.Coefficients.Count ? function.Coefficients[index] : 0)
            .Select((stored, index) => infos[index].IsValue ? stored / StoredUnitsPerValue : stored)
            .ToArray();
        return new EnvironmentForm(function.Kind, coefficients);
    }

    /// <summary>Rounds a value to stored units, such as -12.5 to -1250, and checks that a step count is whole.</summary>
    private static int ToStoredUnits(decimal value, CoefficientInfo info, string name)
    {
        var scaled = info.IsValue
            ? decimal.Round(value * StoredUnitsPerValue, MidpointRounding.AwayFromZero)
            : value;
        if (scaled != decimal.Truncate(scaled) || scaled < int.MinValue || scaled > int.MaxValue)
        {
            throw new ArgumentException($"The {name} {info.Label} must be a whole number in range, not {value}.");
        }
        return (int)scaled;
    }
}
