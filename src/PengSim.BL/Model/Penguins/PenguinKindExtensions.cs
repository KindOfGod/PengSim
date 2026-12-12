namespace PengSim.BL.Model.Penguins;

/// <summary>Which hyperparameters and code segments each penguin kind uses.</summary>
public static class PenguinKindExtensions
{
    /// <summary>Whether the kind reads the neighbor weight, wind weight and sight range from <see cref="HuddleHyperparameters"/>.</summary>
    public static bool UsesHyperparameters(this PenguinKind kind)
    {
        return kind == PenguinKind.LegacyHuddle || kind.TracksWellbeing();
    }

    /// <summary>Whether the kind accumulates wellbeing and also reads the forecast steps.</summary>
    public static bool TracksWellbeing(this PenguinKind kind)
    {
        return kind is PenguinKind.MinimalHuddle or PenguinKind.PersistentHuddle or PenguinKind.DirectHuddle
            or PenguinKind.ReevaluatingHuddle or PenguinKind.DensityHuddle or PenguinKind.ShelterHuddle
            or PenguinKind.LeewardHuddle or PenguinKind.WindFollowingHuddle or PenguinKind.DenseEdgeHuddle;
    }

    /// <summary>
    /// How many hyperparameters the kind reads, counted from the start of their fixed order: three for LegacyHuddle,
    /// all four for the wellbeing kinds, and none otherwise.
    /// </summary>
    public static int HyperparameterCount(this PenguinKind kind)
    {
        if (kind.TracksWellbeing())
        {
            return HuddleHyperparameters.Count;
        }
        return kind.UsesHyperparameters() ? HuddleHyperparameters.Count - 1 : 0;
    }

    /// <summary>The hyperparameters the factory and the parameter form start from for this kind.</summary>
    public static HuddleHyperparameters DefaultHyperparameters(this PenguinKind kind)
    {
        return kind is PenguinKind.LeewardHuddle or PenguinKind.WindFollowingHuddle or PenguinKind.DenseEdgeHuddle
            ? HuddleHyperparameters.LeewardDefault
            : HuddleHyperparameters.Default;
    }
}
