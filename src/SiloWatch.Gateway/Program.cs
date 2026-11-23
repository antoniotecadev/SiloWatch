using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SiloWatch.Gateway;
using SiloWatch.Gateway.Armazenamento;
using SiloWatch.Gateway.Conectores;
using SiloWatch.Gateway.Servidor;
using SiloWatch.Gateway.Trabalho;

// Gateway SiloWatch: corre na fábrica, lê os sensores e envia para a API.
//   dotnet run --project src/SiloWatch.Gateway            → modo normal (recolha + envio)
//   dotnet run --project src/SiloWatch.Gateway -- testar  → testa os conectores e sai

var builder = Host.CreateApplicationBuilder(args);

// ---------- Configuração (validada no arranque) ----------

builder.Services.AddOptions<OpcoesGateway>()
    .Bind(builder.Configuration.GetSection(OpcoesGateway.Seccao))
    .ValidateDataAnnotations()
    .ValidateOnStart()
    .PostConfigure(o =>
    {
        // Pasta relativa = relativa à pasta do projecto/aplicação, não ao sítio de onde se corre o comando.
        if (!Path.IsPathRooted(o.PastaDados))
            o.PastaDados = Path.Combine(builder.Environment.ContentRootPath, o.PastaDados);
        Directory.CreateDirectory(o.PastaDados);
    });

// ---------- Serviços ----------

builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddDbContextFactory<BufferDbContext>((sp, db) =>
{
    var pasta = sp.GetRequiredService<IOptions<OpcoesGateway>>().Value.PastaDados;
    db.UseSqlite($"Data Source={Path.Combine(pasta, "buffer.db")}");
});
builder.Services.AddSingleton<BufferLeituras>();

builder.Services.AddHttpClient(ClienteServidor.NomeCliente, (sp, http) =>
{
    var o = sp.GetRequiredService<IOptions<OpcoesGateway>>().Value;
    http.BaseAddress = new Uri(o.UrlServidor);
    http.Timeout = TimeSpan.FromSeconds(o.TimeoutPedidoSegundos);
});
builder.Services.AddSingleton<IClienteServidor, ClienteServidor>();

builder.Services.AddSingleton<FabricaConectores>();
builder.Services.AddSingleton<GestorConfiguracao>();
builder.Services.AddSingleton<ServicoRecolha>();
builder.Services.AddSingleton<ServicoEnvio>();

var modoTeste = args.Contains("testar", StringComparer.OrdinalIgnoreCase);
if (!modoTeste)
{
    builder.Services.AddHostedService<RecolhaWorker>();
    builder.Services.AddHostedService<EnvioWorker>();
}

var host = builder.Build();

// O buffer tem de existir antes de os workers arrancarem.
await host.Services.GetRequiredService<BufferLeituras>().InicializarAsync();

if (modoTeste)
    return await TesteLigacao.ExecutarAsync(host.Services, CancellationToken.None);

await host.RunAsync();
return 0;
