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

    /// <summary>Approaches a promising group cell one local step at a time.</summary>
    DirectHuddle = 5,

    /// <summary>Chooses the best visible group cell anew each turn and takes one local step toward it.</summary>
    ReevaluatingHuddle = 6,

    /// <summary>Prioritizes denser visible group neighborhoods in stage two.</summary>
    DensityHuddle = 7,

    /// <summary>Compares group-edge targets using the full shelter around each candidate within sight.</summary>
    ShelterHuddle = 8,

    /// <summary>Favors improved group fields on the leeward side.</summary>
    LeewardHuddle = 9,

    /// <summary>Follows the group edge downwind when visible shelter is insufficient.</summary>
    WindFollowingHuddle = 10,

    /// <summary>Allows incremental gathering and follows only sufficiently dense group edges.</summary>
    DenseEdgeHuddle = 11,
}
