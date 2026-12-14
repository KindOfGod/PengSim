namespace PengSim.BL.Model.Penguins;

/// <summary>The decision stage of a wellbeing penguin's last plan, logged as <c>planning_stage</c>.</summary>
internal enum PlanningStage
{
    /// <summary>The penguin has not planned yet.</summary>
    NotPlanned = 0,

    /// <summary>It stays or steps to a neighbor whose forecast is positive, or it is boxed in.</summary>
    Local = 1,

    /// <summary>It heads for a visible shelter target.</summary>
    Shelter = 2,

    /// <summary>It follows the group edge downwind.</summary>
    EdgeFollowing = 3,

    /// <summary>It explores a free neighbor in its seeded direction order.</summary>
    Exploring = 4,
}
