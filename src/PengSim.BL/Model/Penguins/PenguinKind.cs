namespace PengSim.BL.Model.Penguins;

/// <summary>The movement behavior every penguin in a run uses.</summary>
public enum PenguinKind
{
    /// <summary>Steps toward the map center whenever a closer cell is free.</summary>
    CenterApproaching,

    /// <summary>Seeks nearby penguins and wind shelter using weighted hex rings.</summary>
    MinimalHuddle = 2,
}
