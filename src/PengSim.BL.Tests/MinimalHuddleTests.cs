using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Logger;
using PengSim.BL.Model.Penguins;
using PengSim.BL.Serialization;
using Xunit.Abstractions;

namespace PengSim.BL.Tests;

public sealed class MinimalHuddleTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(42, true)]
    [InlineData(42, false)]
    [InlineData(43, false)]
    [InlineData(44, false)]
    public void Starting_weights_form_groups_and_replay_every_parallel_step(ushort seed, bool wellbeing)
    {
        ISimulationParametersCodec codec = new SimulationParametersCodec(new EnvironmentFunctionFactory());
        var code = $"19y19y19y50y0y2y{seed:X}y64y0z2328y0z1F4y0zn7D0y2y1yA";
        if (wellbeing)
        {
            code = $"19y19y19y50y0y3y{seed:X}y64y0z2328y0z1F4y0zn7D0y2y1yAy4";
        }
        using var first = new SimulationEngine(codec, new PenguinFactory(), new PenguinDistributionFactory(), new LoggerFactory());
        using var replay = new SimulationEngine(codec, new PenguinFactory(), new PenguinDistributionFactory(), new LoggerFactory());
        first.CreateSimulation(code, LoggingKind.None, 1).Exec();
        replay.CreateSimulation(codec.Encode(first.Parameters!), LoggingKind.None, 1).Exec();
        for (var i = 0; i < first.Iterations.Count; i++)
        {
            var cells = first.Iterations[i].Positions;
            Assert.Equal(cells.ToArray(), replay.Iterations[i].Positions.ToArray());
            Assert.Equal(cells.Count, cells.Distinct().Count());
        }
        var initial = CountSocialBirds(first.Iterations[0]);
        var final = CountSocialBirds(first.Iterations[^1]);
        output.WriteLine($"Birds with direct neighbors: {initial} -> {final} of 80.");
        Assert.True(final > initial);
    }

    private static int CountSocialBirds(ISimulationStep frame)
    {
        return frame.Positions.Count(cell => frame.Positions.Any(other => frame.Map.Distance(cell, other) == 1));
    }
}
