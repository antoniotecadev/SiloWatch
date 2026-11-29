using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SiloWatch.Application.Notificacoes;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Infrastructure.Notificacoes;

/// <summary>Secção "Email" do appsettings.json. Sem Servidor, os emails só são escritos no log (simulados).</summary>
public sealed class OpcoesEmail
{
    public const string Seccao = "Email";

    /// <summary>Servidor SMTP. Na demonstração: o Mailpit do docker-compose (localhost:1025).</summary>
    public string? Servidor { get; set; }
    public int Porta { get; set; } = 25;
    public bool UsarSsl { get; set; }
    public string Remetente { get; set; } = "SiloWatch <alertas@silowatch.local>";
    public string? Utilizador { get; set; }
    public string? PalavraPasse { get; set; }
}

/// <summary>
/// Email por SMTP (RF-21). Usa o SmtpClient do próprio .NET: chega para um servidor SMTP simples
/// (Mailpit, Postfix, SMTP do fornecedor). O documento previa o MailKit, que pode substituí-lo sem
/// mexer em mais nada (ver ADR 0009).
/// </summary>
internal sealed class CanalEmail(IOptions<OpcoesEmail> opcoes, ILogger<CanalEmail> log) : ICanalNotificacao
{
    public string Nome => "Email";
    public bool UsaTelefone => false;

    public async Task<EstadoNotificacao> EnviarAsync(string destino, string assunto, string corpo, CancellationToken ct)
    {
        var o = opcoes.Value;
        if (string.IsNullOrWhiteSpace(o.Servidor))
        {
            log.LogInformation("Email simulado (Email:Servidor não configurado) para {Destino}: {Assunto}\n{Corpo}", destino, assunto, corpo);
            return EstadoNotificacao.Simulada;
        }

        using var mensagem = new MailMessage
        {
            From = new MailAddress(ExtrairEndereco(o.Remetente), ExtrairNome(o.Remetente)),
            Subject = assunto,
            Body = corpo,
            IsBodyHtml = false,
            BodyEncoding = System.Text.Encoding.UTF8,
            SubjectEncoding = System.Text.Encoding.UTF8
        };
        mensagem.To.Add(destino);

        using var cliente = new SmtpClient(o.Servidor, o.Porta) { EnableSsl = o.UsarSsl, Timeout = 15_000 };
        if (!string.IsNullOrWhiteSpace(o.Utilizador))
            cliente.Credentials = new NetworkCredential(o.Utilizador, o.PalavraPasse);

        await cliente.SendMailAsync(mensagem, ct);
        log.LogInformation("Email enviado para {Destino}: {Assunto}", destino, assunto);
        return EstadoNotificacao.Enviada;
    }

    // "SiloWatch <alertas@x>" → nome e endereço.
    private static string ExtrairEndereco(string remetente) =>
        remetente.Contains('<') ? remetente[(remetente.IndexOf('<') + 1)..].TrimEnd('>', ' ') : remetente.Trim();

    private static string ExtrairNome(string remetente) =>
        remetente.Contains('<') ? remetente[..remetente.IndexOf('<')].Trim() : "SiloWatch";
}

/// <summary>SMS simulado (RF-21): escreve no log o que seria enviado. Trocável por um fornecedor real.</summary>
internal sealed class CanalSmsSimulado(ILogger<CanalSmsSimulado> log) : ICanalNotificacao
{
    public string Nome => "SMS";
    public bool UsaTelefone => true;

    public Task<EstadoNotificacao> EnviarAsync(string destino, string assunto, string corpo, CancellationToken ct)
    {
        log.LogInformation("SMS simulado para {Destino}: {Texto}", destino, corpo);
        return Task.FromResult(EstadoNotificacao.Simulada);
    }
}

/// <summary>WhatsApp simulado (RF-21).</summary>
internal sealed class CanalWhatsAppSimulado(ILogger<CanalWhatsAppSimulado> log) : ICanalNotificacao
{
    public string Nome => "WhatsApp";
    public bool UsaTelefone => true;

    public Task<EstadoNotificacao> EnviarAsync(string destino, string assunto, string corpo, CancellationToken ct)
    {
        log.LogInformation("WhatsApp simulado para {Destino}: {Texto}", destino, corpo);
        return Task.FromResult(EstadoNotificacao.Simulada);
    }
}
