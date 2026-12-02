using PengSim.BL.Contracts;

namespace PengSim.UI.Session;

/// <summary>Collects one environment function from the user: first its kind, then that kind's coefficients.</summary>
internal interface IEnvironmentFunctionForm
{
    /// <summary>
    /// Prompts on <paramref name="screen"/> under <paramref name="title"/> for the function of
    /// <paramref name="quantity"/>, showing the <paramref name="entered"/> answers and the coefficients
    /// of this function entered so far. Values are rounded to the precision of
    /// <see cref="IEnvironmentFunction.ValueScale"/>. Steps at which something changes are limited to
    /// <paramref name="simulatedSteps"/>. Returns null when the user goes back with Escape. The value
    /// range is not checked, because <see cref="ISimulationParameters.Validate"/> checks it over all steps.
    /// </summary>
    IEnvironmentFunction? Read(
        ISessionScreen screen, string title, EnvironmentQuantity quantity, int simulatedSteps,
        IReadOnlyList<string> entered);

    /// <summary>
    /// Returns a one-line summary of <paramref name="function"/> for the answers shown in the form,
    /// such as "Temperature: sine, middle -5.00 °C, swing 3.00 °C, period 24 steps, shift 0 steps".
    /// </summary>
    string Describe(EnvironmentQuantity quantity, IEnvironmentFunction function);
}
