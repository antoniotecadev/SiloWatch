using System.Text.Json.Serialization;
using Scalar.AspNetCore;
using SiloWatch.Api;
using SiloWatch.Api.Endpoints;
using SiloWatch.Application.Cadastros;
using SiloWatch.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var ligacao = builder.Configuration.GetConnectionString("SiloWatch")
    ?? throw new InvalidOperationException("Falta a connection string 'SiloWatch'.");

builder.Services.AddInfrastructure(ligacao);
builder.Services.AddScoped<CadastroService>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ExcecaoDominioHandler>();
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

app.UseExceptionHandler();

app.MapOpenApi();                 // /openapi/v1.json
app.MapScalarApiReference();      // /scalar: página para experimentar a API
app.MapGet("/", () => Results.Redirect("/scalar")).ExcludeFromDescription();

app.MapCadastros();
app.MapSimulador();

await app.PrepararBaseDadosAsync();

app.Run();

// Permite aos testes de integração (semana 2) arrancar a API em memória.
public partial class Program { }
