namespace PengSim.CLI.Arguments;

/// <summary>The help text printed for <c>--help</c>.</summary>
internal static class Usage
{
    /// <summary>Lists every option with its format and an example.</summary>
    public const string Text = """
        Runs one PengSim simulation and always logs it to logs/csv/ or logs/parquet/.

        Usage:
          dotnet run --project src/PengSim.CLI -c Release -- --log <csv|parquet> [options]

        Logging (always):
          --log <csv|parquet>         Log file format. Required.
          --log-interval <n>          Log every nth step, plus the last one. Default 1.

        Replay a run:
          --code <parameter code>     Use the parameters of a code. No other parameter options are allowed.

        Or give every parameter:
          --side-a <n>                Map top and bottom length, at least 1.
          --side-b <n>                Map falling diagonal length, at least 1.
          --side-c <n>                Map rising diagonal length, at least 1.
          --penguins <n>              Number of penguins, at most the map's cell count.
          --distribution <name|n>     Start distribution: uniform (0) or cluster (1).
          --kind <name|n>             Penguin kind: centerapproaching (0) or huddling (1).
          --steps <n>                 Steps to simulate.
          --wind-direction <function> Direction the wind comes from, in degrees (0 = north, clockwise).
          --wind-speed <function>     Wind speed in m/s.
          --temperature <function>    Air temperature in °C.
          --seed <n>                  Seed from 0 to 65535. Default: random, printed in the parameter code.

        Functions over the steps (values are decimals, steps are whole numbers):
          constant:<value>
          linear:<start>,<change>,<steps>
          sine:<middle>,<swing>,<period steps>,<shift steps>
          step:<before>,<after>,<switch step>

        Example:
          dotnet run --project src/PengSim.CLI -c Release -- --log parquet --log-interval 10 \
            --side-a 60 --side-b 60 --side-c 60 --penguins 3000 --distribution cluster --kind huddling \
            --steps 20000 --wind-direction constant:270 --wind-speed constant:8 --temperature constant:-20
        """;
}
