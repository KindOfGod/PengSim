namespace PengSim.BL.Model.Penguins;

/// <summary>The movement behavior every penguin in a run uses.</summary>
public enum PenguinKind
{
    /// <summary>Steps toward the map center whenever a closer cell is free.</summary>
    CenterApproaching,

    /// <summary>Keeps its body temperature in a comfort range by joining, leaving and circling huddles.</summary>
    Huddling,
}
