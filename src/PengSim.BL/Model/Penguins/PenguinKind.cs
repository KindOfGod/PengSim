namespace PengSim.BL.Model.Penguins;

/// <summary>The movement behavior every penguin in a run uses.</summary>
public enum PenguinKind
{
    /// <summary>Steps toward the map center whenever a closer cell is free.</summary>
    CenterApproaching,

    /// <summary>Chooses a local position using its thermoregulation, energy reserve and nearby penguins.</summary>
    Thermal,
}
