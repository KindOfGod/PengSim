using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Penguins;

namespace PengSim.Web.Model;

/// <summary>All parameters of a code as the page edits them.</summary>
/// <param name="Hyperparameters">The kind's hyperparameters in their fixed order, at most as many as the kind takes.</param>
internal sealed record ParameterForm(
    ushort SideA,
    ushort SideB,
    ushort SideC,
    ushort Penguins,
    PenguinDistribution Distribution,
    PenguinKind Kind,
    ushort[] Hyperparameters,
    ushort Seed,
    int Steps,
    EnvironmentForm WindDirection,
    EnvironmentForm WindSpeed,
    EnvironmentForm Temperature);

/// <summary>An environment function as the page edits it.</summary>
/// <param name="Coefficients">
/// The coefficients in the kind's order. Values are in the variable's unit, such as a wind factor of 1.25, and steps are whole.
/// </param>
internal sealed record EnvironmentForm(EnvironmentFunctionKind Kind, decimal[] Coefficients);
