using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Notificacoes;

/// <summary>
/// Um canal de notificação (RF-21): email a sério; SMS e WhatsApp com implementação simulada.
/// A aplicação só conhece esta interface, por isso trocar o SMS simulado por um fornecedor real
/// é escrever uma classe nova na Infrastructure, sem mexer no resto.
/// </summary>
public interface ICanalNotificacao
{
    /// <summary>"Email", "SMS" ou "WhatsApp".</summary>
    string Nome { get; }

    /// <summary>true = o destino é o telefone; false = o email.</summary>
    bool UsaTelefone { get; }

    /// <summary>Devolve Enviada ou Simulada. Lança excepção se o envio falhar.</summary>
    Task<EstadoNotificacao> EnviarAsync(string destino, string assunto, string corpo, CancellationToken ct);
}

public enum PerfilDestinatario { Director, Gestor, Operador, Tecnico }

/// <summary>Uma pessoa que recebe alertas. Até existirem utilizadores (semana 4), vem da configuração.</summary>
public sealed class Destinatario
{
    public string Nome { get; set; } = string.Empty;
    public PerfilDestinatario Perfil { get; set; }
    public string? Email { get; set; }
    public string? Telefone { get; set; }
}

/// <summary>Secção "Notificacoes" do appsettings.json.</summary>
public sealed class OpcoesNotificacoes
{
    public const string Seccao = "Notificacoes";

    public List<Destinatario> Destinatarios { get; set; } = [];

    /// <summary>Endereço público da API, para pôr uma ligação no email (ex.: http://localhost:5080).</summary>
    public string? UrlBase { get; set; }
}
