using System.Text.Json.Serialization;
using PengSim.BL.Contracts;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Penguins;
using PengSim.BL.Serialization;
using PengSim.Web.Contracts;
using PengSim.Web.Model;

const string Url = "http://localhost:5080";

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(Url);
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddSingleton<IEnvironmentFunctionFactory, EnvironmentFunctionFactory>();
builder.Services.AddSingleton<ISimulationParametersCodec, SimulationParametersCodec>();
builder.Services.AddSingleton<ICodeEditor, CodeEditor>();

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/schema", () =>
{
    return new
    {
        Distributions = Enum.GetNames<PenguinDistribution>(),
        Kinds = Enum.GetValues<PenguinKind>().Select(kind => new
        {
            Name = kind.ToString(),
            Number = (int)kind,
            Defaults = kind.DefaultHyperparameters().ToList().Take(kind.HyperparameterCount()),
        }),
        HyperparameterNames = new[] { "neighbor weight", "wind weight", "sight range", "forecast steps" },
        EnvironmentKinds = EnvironmentCoefficients.ByKind.Select(pair => new
        {
            Name = pair.Key.ToString(),
            Coefficients = pair.Value,
        }),
    };
});
app.MapPost("/api/decode", (CodeRequest request, ICodeEditor editor) =>
{
    return Respond(() => editor.Decode(request.Code));
});
app.MapPost("/api/encode", (ParameterForm form, ICodeEditor editor) =>
{
    return Respond(() => new CodeRequest(editor.Encode(form)));
});

Console.WriteLine($"Code editor at {Url}");
app.Run();

static IResult Respond(Func<object> action)
{
    try
    {
        return Results.Ok(action());
    }
    catch (Exception exception) when (exception is ArgumentException or FormatException or OverflowException)
    {
        return Results.BadRequest(new { Error = exception.Message });
    }
}

/// <summary>A parameter code sent to or returned by the page.</summary>
internal sealed record CodeRequest(string Code);
