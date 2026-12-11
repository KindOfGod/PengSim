using System.Globalization;
using System.Numerics;
using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Penguins;

namespace PengSim.BL.Serialization;

/// <inheritdoc />
/// <remarks>
/// The code starts with eleven segments joined with <see cref="SegmentDelimiter"/>, in this order: the three sides,
/// population, distribution, penguin kind, seed, steps, wind direction, wind speed, and temperature.
/// LegacyHuddle appends X, Y and Z. MinimalHuddle appends X, Y, Z and H.
/// Whole numbers are written as uppercase hex numbers without leading zeros.
/// An environment segment holds the function kind followed by its coefficients, joined with
/// <see cref="CoefficientDelimiter"/>. Coefficients are hex numbers with a leading <see cref="NegativeMarker"/>
/// when negative, and trailing zero coefficients are left out. For example, <c>2zn1F4z12CzC</c> is a sine
/// with offset -5.00, amplitude 3.00, and a period of 12 steps.
/// </remarks>
public sealed class SimulationParametersCodec(IEnvironmentFunctionFactory environmentFunctionFactory)
    : ISimulationParametersCodec
{
    /// <summary>Separates the segments. It is not a hex digit, so it cannot appear inside a segment.</summary>
    private const char SegmentDelimiter = 'y';

    /// <summary>Separates the kind and coefficients inside an environment segment. It is not a hex digit either.</summary>
    private const char CoefficientDelimiter = 'z';

    /// <summary>
    /// Marks a negative coefficient. It is a letter rather than <c>-</c>, so the whole code stays one word that a
    /// double click selects, and it is not a hex digit or a delimiter, so it cannot be confused with either.
    /// </summary>
    private const char NegativeMarker = 'n';

    /// <summary>The number of common segments in every code.</summary>
    private const int CommonSegmentCount = 11;

    /// <inheritdoc />
    public string Encode(ISimulationParameters parameters)
    {
        string[] segments =
        [
            IntegerToHex(parameters.SideA),
            IntegerToHex(parameters.SideB),
            IntegerToHex(parameters.SideC),
            IntegerToHex(parameters.PenguinPopulation),
            IntegerToHex((ushort)parameters.PenguinDistribution),
            IntegerToHex((ushort)parameters.PenguinKind),
            IntegerToHex(parameters.Seed),
            IntegerToHex(parameters.SimulatedSteps),
            EncodeEnvironmentFunction(parameters.WindDirection),
            EncodeEnvironmentFunction(parameters.WindSpeed),
            EncodeEnvironmentFunction(parameters.Temperature),
        ];

        if (parameters.PenguinKind is PenguinKind.MinimalHuddle or PenguinKind.PersistentHuddle or PenguinKind.DirectHuddle or PenguinKind.ReevaluatingHuddle or PenguinKind.DensityHuddle or PenguinKind.ShelterHuddle or PenguinKind.LeewardHuddle or PenguinKind.WindFollowingHuddle or PenguinKind.DenseEdgeHuddle or PenguinKind.LegacyHuddle)
        {
            var huddle = parameters.Huddle;
            segments = [.. segments, IntegerToHex(huddle.NeighborWeight), IntegerToHex(huddle.WindWeight),
                IntegerToHex(huddle.SightRange)];
            if (parameters.PenguinKind is PenguinKind.MinimalHuddle or PenguinKind.PersistentHuddle or PenguinKind.DirectHuddle or PenguinKind.ReevaluatingHuddle or PenguinKind.DensityHuddle or PenguinKind.ShelterHuddle or PenguinKind.LeewardHuddle or PenguinKind.WindFollowingHuddle or PenguinKind.DenseEdgeHuddle)
            {
                segments = [.. segments, IntegerToHex(huddle.ForecastSteps)];
            }
        }
        return string.Join(SegmentDelimiter, segments);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Throws an <see cref="ArgumentException"/> when the segment count is wrong, an environment function
    /// is unknown or malformed, or the decoded parameters are invalid, and a <see cref="FormatException"/> or
    /// <see cref="OverflowException"/> when a segment is not a hex number that fits its field.
    /// </remarks>
    public ISimulationParameters Decode(string code)
    {
        var segments = code.Split(SegmentDelimiter);
        if (segments.Length < CommonSegmentCount)
        {
            throw new ArgumentException(
                $"The code must contain at least {CommonSegmentCount} segments.", nameof(code));
        }

        var kind = (PenguinKind)HexToInteger<ushort>(segments[5]);
        var minimal = kind is PenguinKind.MinimalHuddle or PenguinKind.PersistentHuddle or PenguinKind.DirectHuddle or PenguinKind.ReevaluatingHuddle or PenguinKind.DensityHuddle or PenguinKind.ShelterHuddle or PenguinKind.LeewardHuddle or PenguinKind.WindFollowingHuddle or PenguinKind.DenseEdgeHuddle;
        var expectedCount = CommonSegmentCount + (kind switch
        {
            PenguinKind.MinimalHuddle or PenguinKind.PersistentHuddle or PenguinKind.DirectHuddle or PenguinKind.ReevaluatingHuddle or PenguinKind.DensityHuddle or PenguinKind.ShelterHuddle or PenguinKind.LeewardHuddle or PenguinKind.WindFollowingHuddle or PenguinKind.DenseEdgeHuddle => 4,
            PenguinKind.LegacyHuddle => 3,
            _ => 0
        });
        if (segments.Length != expectedCount)
        {
            throw new ArgumentException($"Expected {expectedCount} segments for {kind}.", nameof(code));
        }

        var parameters = new SimulationParameters
        {
            SideA = HexToInteger<ushort>(segments[0]),
            SideB = HexToInteger<ushort>(segments[1]),
            SideC = HexToInteger<ushort>(segments[2]),
            PenguinPopulation = HexToInteger<ushort>(segments[3]),
            PenguinDistribution = (PenguinDistribution)HexToInteger<ushort>(segments[4]),
            PenguinKind = kind,
            Huddle = minimal || kind == PenguinKind.LegacyHuddle
                ? new HuddleSettings(HexToInteger<ushort>(segments[11]), HexToInteger<ushort>(segments[12]),
                    HexToInteger<ushort>(segments[13]),
                    minimal ? HexToInteger<ushort>(segments[14]) : HuddleSettings.Default.ForecastSteps)
                : HuddleSettings.Default,
            Seed = HexToInteger<ushort>(segments[6]),
            SimulatedSteps = HexToInteger<int>(segments[7]),
            WindDirection = DecodeEnvironmentFunction(segments[8]),
            WindSpeed = DecodeEnvironmentFunction(segments[9]),
            Temperature = DecodeEnvironmentFunction(segments[10]),
        };

        parameters.Validate();
        return parameters;
    }

    /// <summary>Writes the kind and the coefficients without trailing zeros, for example <c>0z1F4</c> for a constant 5.00.</summary>
    private static string EncodeEnvironmentFunction(IEnvironmentFunction function)
    {
        var coefficients = function.Coefficients;
        var count = coefficients.Count;
        while (count > 0 && coefficients[count - 1] == 0)
        {
            count--;
        }

        var parts = new string[count + 1];
        parts[0] = IntegerToHex((byte)function.Kind);
        for (var i = 0; i < count; i++)
        {
            parts[i + 1] = SignedIntegerToHex(coefficients[i]);
        }

        return string.Join(CoefficientDelimiter, parts);
    }

    /// <summary>Reads an environment segment written by <see cref="EncodeEnvironmentFunction"/>.</summary>
    private IEnvironmentFunction DecodeEnvironmentFunction(string segment)
    {
        var parts = segment.Split(CoefficientDelimiter);
        var kind = (EnvironmentFunctionKind)HexToInteger<byte>(parts[0]);

        var coefficients = new int[parts.Length - 1];
        for (var i = 0; i < coefficients.Length; i++)
        {
            coefficients[i] = HexToSignedInteger(parts[i + 1]);
        }

        return environmentFunctionFactory.Create(kind, coefficients);
    }

    /// <summary>Writes a whole number as an uppercase hex number without leading zeros.</summary>
    private static string IntegerToHex<T>(T value) where T : struct, IBinaryInteger<T>
    {
        return value.ToString("X", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Writes a signed number as <see cref="NegativeMarker"/> plus the hex of its magnitude when negative, because
    /// hex formatting alone would write the two's complement, such as <c>FFFFFE0C</c> for -500.
    /// </summary>
    private static string SignedIntegerToHex(int value)
    {
        if (value >= 0)
        {
            return IntegerToHex(value);
        }

        // Widening first keeps the magnitude of int.MinValue representable.
        var magnitude = (uint)-(long)value;
        return NegativeMarker + IntegerToHex(magnitude);
    }

    /// <summary>Reads a hex segment written by <see cref="IntegerToHex{T}"/>.</summary>
    private static T HexToInteger<T>(string segment) where T : struct, IBinaryInteger<T>
    {
        return T.Parse(segment, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Reads a signed hex number written by <see cref="SignedIntegerToHex"/>. Throws an
    /// <see cref="OverflowException"/> when the value does not fit an <see cref="int"/>.
    /// </summary>
    /// <remarks>
    /// The magnitude is read as unsigned, because <see cref="int"/> hex parsing would accept
    /// two's complement and read <c>FFFFFE0C</c> as -500 instead of rejecting it.
    /// </remarks>
    private static int HexToSignedInteger(string segment)
    {
        var isNegative = segment.StartsWith(NegativeMarker);
        var magnitude = HexToInteger<uint>(isNegative ? segment[1..] : segment);
        return checked((int)(isNegative ? -(long)magnitude : magnitude));
    }
}
