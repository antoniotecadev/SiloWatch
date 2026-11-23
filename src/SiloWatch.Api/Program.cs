using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Scalar.AspNetCore;
using SiloWatch.Api;
using SiloWatch.Api.Autenticacao;
using SiloWatch.Api.Endpoints;
using SiloWatch.Application.Cadastros;
using SiloWatch.Application.Gateways;
using SiloWatch.Application.Ingestao;
using SiloWatch.Application.Leituras;
using SiloWatch.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var ligacao = builder.Configuration.GetConnectionString("SiloWatch")
    ?? throw new InvalidOperationException("Falta a connection string 'SiloWatch'.");

// ---------- Serviços (em NestJS: os "providers" dos módulos) ----------

builder.Services.AddInfrastructure(ligacao);
builder.Services.AddScoped<CadastroService>();
builder.Services.AddScoped<GatewayService>();
builder.Services.AddScoped<IngestaoService>();
builder.Services.AddScoped<LeiturasService>();
builder.Services.AddSingleton(TimeProvider.System);

// Autenticação dos gateways pela chave X-Api-Key (RNF-05). Os utilizadores (Identity) chegam na semana 4.
builder.Services.AddAuthentication()
    .AddScheme<AuthenticationSchemeOptions, AutenticacaoGatewayHandler>(AutenticacaoGatewayHandler.Esquema, null);
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AutenticacaoGatewayHandler.Politica, p => p
        .AddAuthenticationSchemes(AutenticacaoGatewayHandler.Esquema)
        .RequireAuthenticatedUser());

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ExcecaoDominioHandler>();
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

// ---------- Pipeline HTTP (em NestJS: middlewares, guards e filtros globais) ----------

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();                 // /openapi/v1.json
app.MapScalarApiReference();      // /scalar: página para experimentar a API
app.MapGet("/", () => Results.Redirect("/scalar")).ExcludeFromDescription();

app.MapCadastros();
app.MapSimulador();
app.MapAquisicao();
app.MapGatewayIngestao();
app.MapLeituras();

await app.PrepararBaseDadosAsync();

app.Run();

// Permite aos testes de integração arrancar a API em memória (WebApplicationFactory<Program>).
public partial class Program { }
