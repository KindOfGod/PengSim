namespace PengSim.BL.Model.Penguins;

/// <summary>Which hyperparameters each penguin kind uses.</summary>
public static class PenguinKindExtensions
{
    /// <summary>
    /// How many hyperparameters the kind reads, counted from the start of their fixed order in
    /// <see cref="HuddleHyperparameters"/>: all of them for the final kind and none otherwise.
    /// </summary>
    public static int HyperparameterCount(this PenguinKind kind)
    {
        return kind == PenguinKind.Final ? HuddleHyperparameters.Count : 0;
    }

    /// <summary>Whether the kind reads any hyperparameters.</summary>
    public static bool UsesHyperparameters(this PenguinKind kind)
    {
        return kind.HyperparameterCount() > 0;
    }
}
