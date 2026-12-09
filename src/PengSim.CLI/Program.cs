using Autofac;
using PengSim.BL;
using PengSim.CLI.Arguments;
using PengSim.CLI.Options;
using PengSim.CLI.Running;

var builder = new ContainerBuilder();
builder.RegisterModule<SimulationModule>();
builder.RegisterType<EnvironmentFunctionSpecParser>().As<IEnvironmentFunctionSpecParser>();
builder.RegisterType<RunOptionsReader>().As<IRunOptionsReader>();
builder.RegisterType<CliRunner>().As<ICliRunner>();

// Disposing the container disposes the engine, which waits until the log file is completely written.
using var container = builder.Build();
return container.Resolve<ICliRunner>().Run(new CommandLineArguments(args));
