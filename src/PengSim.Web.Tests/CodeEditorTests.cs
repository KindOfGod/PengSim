using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Penguins;
using PengSim.BL.Serialization;
using PengSim.Web.Contracts;
using PengSim.Web.Model;

namespace PengSim.Web.Tests;

public sealed class CodeEditorTests
{
    private const string SouthWindCode = "64y64y64y1F4y2y1z2z1zFz4y2Ay2710y0z4650y0z64y0z64";

    private readonly ICodeEditor _editor = CreateEditor();

    [Theory]
    [InlineData(SouthWindCode)]
    [InlineData("AyAyAy50y0y1z2z1zAz4y2Ay64y0z2328y0z64y0z64")]
    [InlineData("19y19y19y50y0y1z0z3z1z9y2Ay64y0z2328y0z64y0z64")]
    [InlineData("19y19y19y50y0y0y2Ay64y2z0z1F4z18z3y1z0z64z64y3z64z96zA")]
    public void Decoding_and_encoding_returns_the_same_code(string code)
    {
        Assert.Equal(code, _editor.Encode(_editor.Decode(code)));
    }

    [Fact]
    public void Environment_values_are_shown_in_their_unit()
    {
        var form = _editor.Decode(SouthWindCode);

        Assert.Equal([180m], form.WindDirection.Coefficients);
        Assert.Equal([1m], form.WindSpeed.Coefficients);
        Assert.Equal([1m], form.Temperature.Coefficients);
        Assert.Equal([2, 1, 15, 4], form.Hyperparameters);
    }

    [Fact]
    public void Changing_one_field_changes_only_its_segment()
    {
        var form = _editor.Decode(SouthWindCode) with
        {
            Steps = 30,
            Hyperparameters = [12, 3, 41],
            Temperature = new EnvironmentForm(EnvironmentFunctionKind.Constant, [1.25m]),
        };

        Assert.Equal("64y64y64y1F4y2y1zCz3z29z4y2Ay1Ey0z4650y0z64y0z7D", _editor.Encode(form));
    }

    [Theory]
    [InlineData(-0.01, 1)]
    [InlineData(1, -0.01)]
    [InlineData(2.01, 1)]
    [InlineData(1, 2.01)]
    public void Rejects_factors_outside_the_scale(double wind, double cold)
    {
        var form = _editor.Decode(SouthWindCode) with
        {
            WindSpeed = new EnvironmentForm(EnvironmentFunctionKind.Constant, [(decimal)wind]),
            Temperature = new EnvironmentForm(EnvironmentFunctionKind.Constant, [(decimal)cold]),
        };
        Assert.Throws<ArgumentOutOfRangeException>(() => _editor.Encode(form));
    }

    [Fact]
    public void A_sight_range_of_zero_is_rejected()
    {
        var form = _editor.Decode(SouthWindCode) with { Hyperparameters = [2, 1, 0] };

        Assert.ThrowsAny<ArgumentException>(() => _editor.Encode(form));
    }

    [Fact]
    public void More_hyperparameters_than_the_kind_takes_are_rejected()
    {
        var form = _editor.Decode(SouthWindCode) with { Hyperparameters = [1, 1, 1, 1, 1] };

        Assert.ThrowsAny<ArgumentException>(() => _editor.Encode(form));
    }

    [Fact]
    public void Step_coefficients_must_be_whole()
    {
        var form = _editor.Decode(SouthWindCode) with
        {
            WindSpeed = new EnvironmentForm(EnvironmentFunctionKind.Step, [1m, 2m, 10.5m]),
        };

        Assert.ThrowsAny<ArgumentException>(() => _editor.Encode(form));
    }

    [Fact]
    public void Malformed_codes_are_rejected()
    {
        Assert.ThrowsAny<Exception>(() => _editor.Decode("nonsense"));
    }

    private static ICodeEditor CreateEditor()
    {
        var factory = new EnvironmentFunctionFactory();
        return new CodeEditor(new SimulationParametersCodec(factory), factory);
    }
}
