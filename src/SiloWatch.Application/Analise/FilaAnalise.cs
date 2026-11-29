using System.Collections.Concurrent;
using System.Threading.Channels;

namespace SiloWatch.Application.Analise;

/// <summary>
/// Fila de silos por analisar (RF-14: "a cada lote de leituras recebido e de hora a hora").
/// A ingestão só põe o Id do silo na fila e responde logo ao gateway; o MotorAnaliseWorker trata da
/// análise em segundo plano. Um silo que já está à espera não entra duas vezes.
/// É um singleton: uma só fila para toda a aplicação.
/// </summary>
public sealed class FilaAnalise
{
    private readonly Channel<Guid> _canal = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true });
    private readonly ConcurrentDictionary<Guid, byte> _pendentes = new();

    public void Pedir(Guid siloId)
    {
        if (_pendentes.TryAdd(siloId, 0))
            _canal.Writer.TryWrite(siloId);
    }

    public void Pedir(IEnumerable<Guid> silos)
    {
        foreach (var siloId in silos)
            Pedir(siloId);
    }

    public async IAsyncEnumerable<Guid> LerAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var siloId in _canal.Reader.ReadAllAsync(ct))
        {
            // Sai dos pendentes antes de ser analisado: leituras que cheguem durante a análise voltam a pô-lo na fila.
            _pendentes.TryRemove(siloId, out _);
            yield return siloId;
        }
    }
}
