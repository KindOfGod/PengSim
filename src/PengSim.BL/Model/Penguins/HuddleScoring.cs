namespace PengSim.BL.Model.Penguins;

/// <summary>The ring depth and fixed-point scale shared by the huddle scores.</summary>
internal static class HuddleScoring
{
    /// <summary>The number of rings around a cell that contribute to its score.</summary>
    public const int Rings = 5;

    /// <summary>The common multiple of 1 through 5, so every 1/d ring weight is a whole number.</summary>
    public const int Scale = 60;
}
