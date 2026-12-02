using Autofac;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Environment;
using PengSim.BL.Serialization;

namespace PengSim.BL;

/// <summary>Registers simulation services with Autofac.</summary>
public sealed class SimulationModule : Module
{
    /// <summary>Registers the engine, the parameter codec, and the environment function factory as one instance each per container.</summary>
    protected override void Load(ContainerBuilder builder)
    {
        builder.RegisterType<SimulationEngine>().As<ISimulationEngine>().SingleInstance();
        builder.RegisterType<SimulationParametersCodec>().As<ISimulationParametersCodec>().SingleInstance();
        builder.RegisterType<EnvironmentFunctionFactory>().As<IEnvironmentFunctionFactory>().SingleInstance();
    }
}
