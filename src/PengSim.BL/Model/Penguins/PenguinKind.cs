namespace PengSim.BL.Model.Penguins;

/// <summary>The movement behavior every penguin in a run uses. The values are part of the parameter code.</summary>
public enum PenguinKind
{
    /// <summary>Steps toward the map center whenever a closer cell is free.</summary>
    CenterApproaching = 0,

    /// <summary>Collects warmth from its field, seeks better fields nearby and in sight, and walks downwind along crowds.</summary>
    Final = 1,
}
