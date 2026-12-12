namespace PengSim.BL.Model.Penguins;

/// <summary>The movement behavior every penguin in a run uses. The values are part of the parameter code.</summary>
public enum PenguinKind
{
    /// <summary>Steps toward the map center whenever a closer cell is free.</summary>
    CenterApproaching = 0,

    /// <summary>Accumulates wellbeing from field shelter, gathers, and follows dense group edges downwind.</summary>
    Huddle = 1,
}
