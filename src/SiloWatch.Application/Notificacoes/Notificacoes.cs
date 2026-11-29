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

/// <summary>Uma pessoa que recebe alertas: um utilizador do SiloWatch ou um destinatário extra da configuração.</summary>
public sealed class Destinatario
{
    public string Nome { get; set; } = string.Empty;
    public PerfilUtilizador Perfil { get; set; }
    public string? Email { get; set; }
    public string? Telefone { get; set; }
}

/// <summary>
/// Os utilizadores activos com estes perfis que têm acesso à unidade (semana 4). Implementado na
/// Infrastructure, sobre o ASP.NET Core Identity.
/// </summary>
public interface IDirectorioUtilizadores
{
    Task<IReadOnlyList<Destinatario>> DestinatariosAsync(Guid unidadeId, IReadOnlyCollection<PerfilUtilizador> perfis, CancellationToken ct);
}

/// <summary>Secção "Notificacoes" do appsettings.json.</summary>
public sealed class OpcoesNotificacoes
{
    public const string Seccao = "Notificacoes";

    /// <summary>Destinatários extra, além dos utilizadores (ex.: uma caixa de correio da equipa de manutenção).</summary>
    public List<Destinatario> Destinatarios { get; set; } = [];

    /// <summary>Endereço público do frontend (Next.js), para a ligação no email (ex.: http://localhost:3000).</summary>
    public string? UrlBase { get; set; }
}
