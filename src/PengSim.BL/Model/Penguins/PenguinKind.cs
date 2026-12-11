namespace PengSim.BL.Model.Penguins;

/// <summary>The movement behavior every penguin in a run uses.</summary>
public enum PenguinKind
{
    /// <summary>Steps toward the map center whenever a closer cell is free.</summary>
    CenterApproaching,

    /// <summary>Seeks nearby penguins and wind shelter using weighted hex rings.</summary>
    LegacyHuddle = 2,

    /// <summary>Tracks accumulated wellbeing and seeks shelter when the local forecast is insufficient.</summary>
    MinimalHuddle = 3,

    /// <summary>Keeps a reachable group target while its field still improves on the current cell.</summary>
    PersistentHuddle = 4,
}
