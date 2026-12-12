namespace PengSim.BL.Model.Penguins;

/// <summary>Which settings and code segments each penguin kind uses.</summary>
public static class PenguinKindExtensions
{
    /// <summary>Whether the kind reads X, Y and Z from <see cref="HuddleSettings"/>.</summary>
    public static bool UsesHuddleSettings(this PenguinKind kind)
    {
        return kind == PenguinKind.LegacyHuddle || kind.TracksWellbeing();
    }

    /// <summary>Whether the kind accumulates wellbeing and also reads the forecast horizon H.</summary>
    public static bool TracksWellbeing(this PenguinKind kind)
    {
        return kind is PenguinKind.MinimalHuddle or PenguinKind.PersistentHuddle or PenguinKind.DirectHuddle
            or PenguinKind.ReevaluatingHuddle or PenguinKind.DensityHuddle or PenguinKind.ShelterHuddle
            or PenguinKind.LeewardHuddle or PenguinKind.WindFollowingHuddle or PenguinKind.DenseEdgeHuddle;
    }

    /// <summary>The settings the factory and the parameter form start from for this kind.</summary>
    public static HuddleSettings DefaultHuddleSettings(this PenguinKind kind)
    {
        return kind is PenguinKind.LeewardHuddle or PenguinKind.WindFollowingHuddle or PenguinKind.DenseEdgeHuddle
            ? HuddleSettings.LeewardDefault
            : HuddleSettings.Default;
    }
}
