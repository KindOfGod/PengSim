using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Logger;
using PengSim.BL.Model.Penguins;
using PengSim.BL.Serialization;

namespace PengSim.BL.Tests;

public sealed class MovementPlanningTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 7)]
    [InlineData(4, 24)]
    public void Frames_follow_seeded_priority_and_keep_each_penguins_best_available_cell(ushort side, ushort population)
    {
        const ushort seed = 42;
        IEnvironmentFunction calm = new ConstantFunction(0);
        ISimulationParameters parameters = new SimulationParameters
        {
            SideA = side, SideB = side, SideC = side,
            Seed = seed, PenguinPopulation = population, SimulatedSteps = 8,
            PenguinKind = PenguinKind.CenterApproaching,
            PenguinDistribution = PenguinDistribution.Uniform,
            WindDirection = calm, WindSpeed = calm, Temperature = calm
        };
        using var engine = new SimulationEngine(
            new SimulationParametersCodec(new EnvironmentFunctionFactory()),
            new PenguinFactory(), new PenguinDistributionFactory(), new LoggerFactory());
        engine.CreateSimulation(parameters, LoggingKind.None, 1);
        var map = engine.Iterations[0].Map;
        var random = new Random(seed);
        var occupied = new HashSet<PenguinPosition>();
        while (occupied.Count < population)
        {
            occupied.Add(map.GetRandomPosition(random));
        }

        var order = Enumerable.Range(0, population).ToArray();
        for (var step = 0; step < parameters.SimulatedSteps; step++)
        {
            var previous = engine.Iterations[^1].Positions;
            var expected = previous.ToArray();
            random.Shuffle(order);
            foreach (var index in order)
            {
                var current = expected[index];
                var neighbors = new PenguinPosition[6];
                var count = map.GetNeighbors(current, neighbors);
                var best = neighbors.Take(count)
                    .Where(cell => !occupied.Contains(cell) && map.Distance(cell, map.Center) < map.Distance(current, map.Center))
                    .OrderBy(cell => map.SquaredEuclideanDistance(cell, map.Center))
                    .FirstOrDefault(current);
                occupied.Remove(current);
                occupied.Add(best);
                expected[index] = best;
            }

            var snapshot = previous.ToArray();
            engine.Step();
            Assert.Equal(snapshot, previous);
            Assert.Equal(expected, engine.Iterations[^1].Positions);
        }
    }
}
