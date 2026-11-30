using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using SiloWatch.Api;
using SiloWatch.Api.Analise;
using SiloWatch.Api.Autenticacao;
using SiloWatch.Api.Endpoints;
using SiloWatch.Application.Acesso;
using SiloWatch.Application.Alertas;
using SiloWatch.Application.Analise;
using SiloWatch.Application.Cadastros;
using SiloWatch.Application.Decisao;
using SiloWatch.Application.Demonstracao;
using SiloWatch.Application.Eventos;
using SiloWatch.Application.Gateways;
using SiloWatch.Application.Ingestao;
using SiloWatch.Application.Leituras;
using SiloWatch.Application.Lotes;
using SiloWatch.Application.Meteorologia;
using SiloWatch.Application.Notificacoes;
using SiloWatch.Application.Painel;
using SiloWatch.Infrastructure;
using SiloWatch.Infrastructure.Meteorologia;
using SiloWatch.Infrastructure.Notificacoes;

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

// Semana 3: motor de análise, alertas e notificações.
builder.Services.AddSingleton<FilaAnalise>();
builder.Services.AddScoped<AnaliseService>();
builder.Services.AddScoped<AlertasService>();
builder.Services.AddScoped<NotificacaoService>();
builder.Services.AddScoped<DemonstracaoService>();
builder.Services.AddHostedService<MotorAnaliseWorker>();
builder.Services.Configure<OpcoesNotificacoes>(builder.Configuration.GetSection(OpcoesNotificacoes.Seccao));
builder.Services.Configure<OpcoesEmail>(builder.Configuration.GetSection(OpcoesEmail.Seccao));

// Semana 4: utilizadores, acesso por unidade, dashboard e tempo real.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUtilizadorActual, UtilizadorActualHttp>();
builder.Services.AddScoped<ControloAcesso>();
builder.Services.AddScoped<PainelService>();
builder.Services.AddSingleton<CanalEventos>();
builder.Services.AddSingleton<GeradorTokens>();
builder.Services.Configure<OpcoesJwt>(builder.Configuration.GetSection(OpcoesJwt.Seccao));
var jwt = builder.Configuration.GetSection(OpcoesJwt.Seccao).Get<OpcoesJwt>() ?? new OpcoesJwt();

// Semana 5: lotes, meteorologia (Open-Meteo, com a previsão de demonstração como alternativa e reserva),
// arejamento e escoamento.
builder.Services.AddScoped<LotesService>();
builder.Services.AddScoped<MeteorologiaService>();
builder.Services.AddScoped<ArejamentoService>();
builder.Services.AddScoped<EscoamentoService>();
builder.Services.AddSingleton(new PreferenciaMeteorologia(
    builder.Configuration.GetValue("Meteorologia:Fonte", FonteMeteorologia.Real)));
builder.Services.AddSingleton<IFornecedorMeteorologia, PrevisaoDemonstracao>();
builder.Services.AddHttpClient<OpenMeteoFornecedor>(c =>
{
    c.BaseAddress = new Uri(builder.Configuration.GetValue("Meteorologia:UrlOpenMeteo", "https://api.open-meteo.com/")!);
    c.Timeout = TimeSpan.FromSeconds(8); // sem internet, não prende a página
});
builder.Services.AddTransient<IFornecedorMeteorologia>(sp => sp.GetRequiredService<OpenMeteoFornecedor>());
builder.Services.AddHostedService<MeteorologiaWorker>();

// Semana 6: escalonamento de alertas críticos não reconhecidos (RN-11, RF-22).
builder.Services.AddScoped<EscalonamentoService>();
builder.Services.AddScoped<SiloWatch.Application.Auditoria.AuditoriaService>();
builder.Services.AddScoped<SiloWatch.Application.Relatorios.RelatorioService>();
builder.Services.Configure<OpcoesEscalonamento>(builder.Configuration.GetSection(OpcoesEscalonamento.Seccao));
builder.Services.AddHostedService<EscalonamentoWorker>();

// Dois tipos de "utilizador":
//  - pessoas, com um JWT no cabeçalho Authorization: Bearer ... (esquema por omissão);
//  - gateways, com a chave no cabeçalho X-Api-Key (RNF-05).
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // mantém os nomes das claims tal como estão no token ("sub", "name", "perfil")
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Emissor,
            ValidAudience = jwt.Audiencia,
            IssuerSigningKey = jwt.ChaveAssinatura(), // falha no arranque se a chave faltar
            NameClaimType = "name",
            RoleClaimType = Politicas.ClaimPerfil,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    })
    .AddScheme<AuthenticationSchemeOptions, AutenticacaoGatewayHandler>(AutenticacaoGatewayHandler.Esquema, null);

var autorizacao = builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AutenticacaoGatewayHandler.Politica, p => p
        .AddAuthenticationSchemes(AutenticacaoGatewayHandler.Esquema)
        .RequireAuthenticatedUser());
Politicas.Registar(autorizacao);

// OpenAPI com o esquema "Bearer": no Scalar, cola-se o token do POST /api/auth/login e os pedidos levam-no.
builder.Services.AddOpenApi(o => o.AddDocumentTransformer((documento, _, _) =>
{
    documento.Components ??= new OpenApiComponents();
    documento.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
    documento.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Token devolvido por POST /api/auth/login."
    };
    documento.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", documento)] = [] }];
    return Task.CompletedTask;
}));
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

app.MapUtilizadores();
app.MapCadastros();
app.MapSimulador();
app.MapAquisicao();
app.MapGatewayIngestao();
app.MapLeituras();
app.MapAnalise();
app.MapPainel();
app.MapDecisao();
app.MapAuditoria();
app.MapRelatorios();

await app.PrepararBaseDadosAsync();

app.Run();

// Permite aos testes de integração arrancar a API em memória (WebApplicationFactory<Program>).
public partial class Program { }
