using Autofac;
using PengSim.BL;
using PengSim.BL.Contracts;
using PengSim.UI.Map;
using PengSim.UI.Rendering;
using PengSim.UI.Session;

if (args is ["--help"] or ["-h"])
{
    Console.WriteLine(ThermalRunOptions.Usage);
    return 0;
}

var builder = new ContainerBuilder();
builder.RegisterModule<SimulationModule>();
builder.RegisterType<HexGridScale>().As<IHexGridScale>();
builder.RegisterType<HeatmapPalette>().As<IHeatmapPalette>();
builder.RegisterInstance<CreateTerminalBuffer>((width, height) => new TerminalBuffer(width, height));
builder.RegisterType<HexHeatmap>().As<IHexHeatmap>();
builder.RegisterType<MapCamera>().As<IMapCamera>();
builder.RegisterType<FrameRenderer>().As<IFrameRenderer>();
builder.RegisterType<EnvironmentDrawer>().As<IEnvironmentDrawer>();
// Each terminal session disposes its screen and presenter when it exits.
builder.RegisterType<TerminalPresenter>().As<ITerminalPresenter>().ExternallyOwned();
builder.RegisterType<SessionScreen>().As<ISessionScreen>().ExternallyOwned();
builder.RegisterType<EnvironmentFunctionForm>().As<IEnvironmentFunctionForm>();
builder.RegisterType<SimulationParameterForm>().As<ISimulationParameterForm>();
builder.RegisterType<SimulationSession>().As<ISimulationSession>();

using var container = builder.Build();
if (args.Length == 0)
{
    container.Resolve<ISimulationSession>().Run();
    return 0;
}

try
{
    var options = ThermalRunOptions.Parse(args);
    ThermalCommand.Run(options, container.Resolve<ISimulationEngine>(),
        container.Resolve<ISimulationParametersCodec>(), container.Resolve<IEnvironmentDrawer>());
    return 0;
}
catch (Exception exception) when (exception is ArgumentException or FormatException or OverflowException)
{
    Console.Error.WriteLine(exception.Message);
    return 2;
}
