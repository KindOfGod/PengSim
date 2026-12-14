using PengSim.BL.Model.Penguins;

namespace PengSim.CLI.Options;

/// <summary>The penguin kind of <c>--kind</c> and the hyperparameters given after it, in their fixed order.</summary>
/// <param name="Kind">The selected kind.</param>
/// <param name="Overrides">
/// The given hyperparameters in the order neighbor weight, wind weight, sight range, forecast steps. Values after
/// the last given one keep their previous value.
/// </param>
internal sealed record KindSelection(PenguinKind Kind, IReadOnlyList<ushort> Overrides)
{
    /// <summary>Returns <paramref name="baseline"/> with the given hyperparameters replaced.</summary>
    public HuddleHyperparameters ApplyTo(HuddleHyperparameters baseline)
    {
        return baseline.WithLeading(Overrides);
    }
}
