namespace PengSim.UI.Session;

/// <summary>Names an environment variable and its unit for the prompts, for example "Temperature" in "°C".</summary>
/// <param name="Name">The variable name at the start of a prompt, such as "Wind speed".</param>
/// <param name="Unit">The unit shown after the value, such as "m/s".</param>
internal readonly record struct EnvironmentQuantity(string Name, string Unit);
