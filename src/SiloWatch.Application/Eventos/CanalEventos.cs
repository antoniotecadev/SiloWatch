using System.Collections.Concurrent;
using System.Threading.Channels;

namespace SiloWatch.Application.Eventos;

/// <summary>
/// Algo mudou e o ecrã deve actualizar-se (RNF-11: um alerta crítico chega ao ecrã em menos de 1 minuto).
/// Tipo: "analise" (o silo foi reanalisado) ou "alerta" (alerta novo, piorou ou mudou de estado).
/// </summary>
public sealed record EventoSiloWatch(string Tipo, Guid UnidadeId, Guid SiloId, Guid? AlertaId, string? Severidade, DateTimeOffset Em);

/// <summary>
/// Publicação/subscrição em memória: o motor e os alertas publicam; cada ecrã ligado ao endpoint
/// GET /api/eventos (Server-Sent Events) tem a sua própria fila. Singleton.
/// Se um ecrã não lê depressa, os eventos mais antigos dele são descartados (o ecrã volta a pedir os dados).
/// </summary>
public sealed class CanalEventos
{
    private readonly ConcurrentDictionary<Guid, Channel<EventoSiloWatch>> _subscritores = new();

    public void Publicar(EventoSiloWatch evento)
    {
        foreach (var canal in _subscritores.Values)
            canal.Writer.TryWrite(evento);
    }

    public Subscricao Subscrever()
    {
        var id = Guid.NewGuid();
        var canal = Channel.CreateBounded<EventoSiloWatch>(new BoundedChannelOptions(100)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });
        _subscritores[id] = canal;
        return new Subscricao(canal.Reader, () => _subscritores.TryRemove(id, out _));
    }

    public int Subscritores => _subscritores.Count;

    public sealed class Subscricao(ChannelReader<EventoSiloWatch> leitor, Action terminar) : IDisposable
    {
        public ChannelReader<EventoSiloWatch> Leitor { get; } = leitor;
        public void Dispose() => terminar();
    }
}
