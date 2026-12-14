namespace PengSim.UI.Session;

/// <summary>Names an environment variable and its unit for the prompts, for example wind direction in degrees.</summary>
/// <param name="Name">The variable name at the start of a prompt, such as "Wind strength".</param>
/// <param name="Unit">The unit shown after the value, such as "x".</param>
/// <param name="IsFactor">Whether the quantity ranges from zero to twice normal.</param>
internal readonly record struct EnvironmentQuantity(string Name, string Unit, bool IsFactor = false);
