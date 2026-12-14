using Autofac;
using PengSim.BL;
using PengSim.CLI.Arguments;
using PengSim.CLI.Options;
using PengSim.CLI.Running;

ICommandLineArguments arguments;
try
{
    arguments = new CommandLineArguments(args);
}
catch (CommandLineUsageException exception)
{
    exception.Report();
    return CommandLineUsageException.ExitCode;
}

if (args.Length == 0 || arguments.IsHelpRequested)
{
    Console.WriteLine(Usage.Text);
    return 0;
}

var builder = new ContainerBuilder();
builder.RegisterModule<SimulationModule>();
builder.RegisterType<EnvironmentFunctionSpec>().As<IEnvironmentFunctionSpec>();
builder.RegisterType<KindOption>().As<IKindOption>();
builder.RegisterType<ParameterOptionsReader>().As<IParameterOptionsReader>();
builder.RegisterType<RunOptionsReader>().As<IRunOptionsReader>();
builder.RegisterType<CliRunner>().As<ICliRunner>();

// Disposing the container disposes the engine, which waits until the log is completely written.
using var container = builder.Build();
try
{
    return container.Resolve<ICliRunner>().Run(arguments);
}
catch (CommandLineUsageException exception)
{
    exception.Report();
    return CommandLineUsageException.ExitCode;
}
