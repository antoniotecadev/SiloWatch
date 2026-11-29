namespace SiloWatch.Domain.Entidades;

/// <summary>Registo de cada aviso enviado por causa de um alerta (RF-21): canal, destino e resultado.</summary>
public class Notificacao
{
    private Notificacao() { }

    public Notificacao(Guid alertaId, string canal, string destino, string assunto,
        EstadoNotificacao estado, string? erro, DateTimeOffset enviadaEm)
    {
        Id = Guid.NewGuid();
        AlertaId = alertaId;
        Canal = canal;
        Destino = destino.Length > 200 ? destino[..200] : destino;
        Assunto = assunto.Length > 300 ? assunto[..300] : assunto;
        Estado = estado;
        Erro = erro is { Length: > 1000 } ? erro[..1000] : erro;
        EnviadaEm = enviadaEm;
    }

    public Guid Id { get; private set; }
    public Guid AlertaId { get; private set; }

    /// <summary>Email, SMS ou WhatsApp.</summary>
    public string Canal { get; private set; } = string.Empty;
    public string Destino { get; private set; } = string.Empty;
    public string Assunto { get; private set; } = string.Empty;
    public EstadoNotificacao Estado { get; private set; }
    public string? Erro { get; private set; }
    public DateTimeOffset EnviadaEm { get; private set; }
}
