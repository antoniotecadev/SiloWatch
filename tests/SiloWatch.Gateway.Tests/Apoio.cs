using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Options;
using SiloWatch.Connectors;
using SiloWatch.Contracts;
using SiloWatch.Gateway;
using SiloWatch.Gateway.Armazenamento;
using SiloWatch.Gateway.Servidor;

namespace SiloWatch.Gateway.Tests;

/// <summary>Relógio controlado pelo teste.</summary>
public sealed class RelogioFixo(DateTimeOffset inicio) : TimeProvider
{
    private DateTimeOffset _agora = inicio;
    public override DateTimeOffset GetUtcNow() => _agora;
    public void Avancar(TimeSpan tempo) => _agora += tempo;
}

/// <summary>IOptionsMonitor que devolve sempre o mesmo objecto (o teste pode alterá-lo).</summary>
public sealed class MonitorFixo<T>(T valor) : IOptionsMonitor<T>
{
    public T CurrentValue { get; } = valor;
    public T Get(string? name) => CurrentValue;
    public IDisposable? OnChange(Action<T, string?> listener) => null;
}

/// <summary>
/// Finge a API. Guarda o que recebeu e comporta-se como a verdadeira: não duplica leituras.
/// Permite simular "sem internet" e "a resposta perdeu-se na rede".
/// </summary>
public sealed class ServidorFalso : IClienteServidor
{
    public bool Ligado { get; set; } = true;

    /// <summary>Depois de N lotes aceites, a ligação cai.</summary>
    public int CairDepoisDeLotes { get; set; } = int.MaxValue;

    /// <summary>Grava o lote mas a resposta "perde-se" (o gateway acha que falhou).</summary>
    public bool PerderResposta { get; set; }

    public ConfiguracaoGateway? Configuracao { get; set; }
    public List<LoteLeituras> Lotes { get; } = [];
    public HashSet<(Guid, DateTimeOffset)> Gravadas { get; } = [];
    public int Duplicadas { get; private set; }

    public Task<ConfiguracaoGateway> ObterConfiguracaoAsync(CancellationToken ct) =>
        Ligado && Configuracao is not null
            ? Task.FromResult(Configuracao)
            : throw new ServidorIndisponivelException("sem ligação (teste)");

    public Task<ResultadoIngestao> EnviarAsync(LoteLeituras lote, CancellationToken ct)
    {
        if (!Ligado || Lotes.Count(l => l.Leituras.Count > 0) >= CairDepoisDeLotes)
            throw new ServidorIndisponivelException("sem ligação (teste)");

        Lotes.Add(lote);
        var gravadas = 0;
        foreach (var l in lote.Leituras)
            if (Gravadas.Add((l.SensorId, l.DataHora))) gravadas++;
            else Duplicadas++;

        if (PerderResposta)
            throw new ServidorIndisponivelException("a resposta perdeu-se (teste)");

        return Task.FromResult(new ResultadoIngestao(lote.Leituras.Count, gravadas, lote.Leituras.Count - gravadas, []));
    }
}

/// <summary>Cria um buffer SQLite num ficheiro temporário, apagado no fim do teste.</summary>
public sealed class BufferTemporario : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "silowatch-testes", Guid.NewGuid().ToString("N"));

    public BufferTemporario(TimeProvider relogio)
    {
        Directory.CreateDirectory(_pasta);
        var opcoes = new DbContextOptionsBuilder<BufferDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_pasta, "buffer.db")};Pooling=False")
            .Options;
        Buffer = new BufferLeituras(new PooledDbContextFactory<BufferDbContext>(opcoes), relogio);
        Buffer.InicializarAsync().GetAwaiter().GetResult();
    }

    public string Pasta => _pasta;
    public BufferLeituras Buffer { get; }

    public void Dispose()
    {
        try { Directory.Delete(_pasta, recursive: true); } catch (IOException) { /* o Windows às vezes ainda tem o ficheiro aberto */ }
    }
}

public static class Leituras
{
    public static readonly DateTimeOffset Inicio = new(2026, 11, 23, 8, 0, 0, TimeSpan.Zero);

    /// <summary>n leituras de um sensor, de 10 em 10 minutos.</summary>
    public static List<LeituraEnvio> Serie(Guid sensor, int n) =>
        Enumerable.Range(0, n)
            .Select(i => new LeituraEnvio(sensor, Inicio.AddMinutes(10 * i), 24 + i * 0.1, QualidadeLeitura.Boa))
            .ToList();

    public static OpcoesGateway Opcoes(string pasta, int tamanhoLote = 500) => new()
    {
        UrlServidor = "http://localhost",
        ChaveApi = new string('x', 40),
        PastaDados = pasta,
        TamanhoLote = tamanhoLote
    };
}
