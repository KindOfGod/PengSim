namespace PengSim.CLI.Arguments;

/// <summary>The help text printed for <c>--help</c>, <c>-h</c>, or no arguments.</summary>
internal static class Usage
{
    /// <summary>Lists every option with its format and an example.</summary>
    public const string Text = """
        Runs one PengSim simulation and logs it to logs/<csv|parquet>/run_<time>/.

        Usage:
          dotnet run --project src/PengSim.CLI -c Release -- --log <csv|parquet> --log-interval <n> [options]

        Logging (always required):
          --log <csv|parquet>         Log file format.
          --log-interval <n>          Log every nth step, plus the last one. At least 1.

        Replay a run:
          --code <parameter code>     Use the parameters of a code. Only --kind may be added, with the code's
                                      kind, to replace hyperparameters for a search.

        Or give every parameter:
          --side-a <n>                Map top and bottom length, at least 1.
          --side-b <n>                Map falling diagonal length, at least 1.
          --side-c <n>                Map rising diagonal length, at least 1.
          --penguins <n>              Number of penguins, at most the map's cell count.
          --distribution <name|n>     uniform (0), cluster (1) or centereduniform (2).
          --kind <name|n>[,<values>]  Penguin kind, such as centerapproaching (0) or denseedgehuddle (11),
                                      optionally followed by hyperparameters (see below).
          --steps <n>                 Steps to simulate.
          --wind-direction <function> Direction the wind comes from, in degrees (0 = north, clockwise).
          --wind-speed <function>     Wind speed in m/s.
          --temperature <function>    Air temperature in °C.
          --seed <n>                  Seed from 0 to 65535. Default: random, kept in the parameter code.

        Hyperparameters, written after the kind and separated by commas, in this order. Values you leave off keep
        the kind's defaults, or the code's values with --code. Kind 2 takes the first three, kinds 3 to 11 all four:
          neighbor_weight             Weight of a nearby bird, or of its absence, in a field score.
          wind_weight                 Extra weight of the upwind side.
          sight_range                 How far a bird sees, in hex steps, at least 1.
          forecast_steps              How many steps ahead wellbeing must stay positive, at least 1.
          Example: --kind denseedgehuddle,2,1,15,4

        Functions over the steps (values are decimals, steps are whole numbers):
          constant:<value>
          linear:<start>,<change>,<steps>
          sine:<middle>,<swing>,<period steps>,<shift steps>
          step:<before>,<after>,<switch step>

        Examples:
          dotnet run --project src/PengSim.CLI -c Release -- --log parquet --log-interval 10 \
            --side-a 100 --side-b 100 --side-c 100 --penguins 500 --distribution centereduniform \
            --kind denseedgehuddle --steps 10000 --wind-direction constant:180 --wind-speed constant:5 \
            --temperature constant:-20
          dotnet run --project src/PengSim.CLI -c Release -- --log csv --log-interval 1 --code <code> \
            --kind denseedgehuddle,3,1,12
        """;
}
