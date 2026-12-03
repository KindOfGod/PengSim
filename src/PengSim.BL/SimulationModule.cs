using Autofac;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Logger;
using PengSim.BL.Model.Penguins;
using PengSim.BL.Serialization;

namespace PengSim.BL;

/// <summary>Registers simulation services with Autofac.</summary>
public sealed class SimulationModule : Module
{
    /// <summary>Registers the engine, the parameter codec, the environment function factory, the penguin factory, the penguin distribution factory, and the logger factory as one instance each per container.</summary>
    protected override void Load(ContainerBuilder builder)
    {
        builder.RegisterType<SimulationEngine>().As<ISimulationEngine>().SingleInstance();
        builder.RegisterType<SimulationParametersCodec>().As<ISimulationParametersCodec>().SingleInstance();
        builder.RegisterType<EnvironmentFunctionFactory>().As<IEnvironmentFunctionFactory>().SingleInstance();
        builder.RegisterType<PenguinFactory>().As<IPenguinFactory>().SingleInstance();
        builder.RegisterType<PenguinDistributionFactory>().As<IPenguinDistributionFactory>().SingleInstance();
        builder.RegisterType<LoggerFactory>().As<ISimulationLoggerFactory>().SingleInstance();
    }
}
