using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Notificacoes;

/// <summary>Silo e unidade do alerta, para a mensagem se perceber sem abrir o sistema.</summary>
public sealed record ContextoAlerta(Guid UnidadeId, string Silo, string Unidade, decimal ToneladasRisco = 0, decimal ValorRiscoKz = 0);

/// <summary>
/// Decide quem recebe cada alerta e por que canal (RF-21), envia e regista cada envio (tabela Notificacoes).
/// Os destinatários são os utilizadores com o perfil certo e acesso à unidade do silo (RF-35), mais os
/// destinatários extra da configuração (Notificacoes:Destinatarios).
///
/// Regras:
///   Operacional, Atenção → Gestor e Operador, por email.
///   Operacional, Crítico → Gestor e Operador, por email, SMS e WhatsApp.
///   Técnico (sensor avariado) → Técnico da TECNIMIL, por email (não incomoda o operador, secção 5).
/// Uma falha de envio fica registada e não impede os outros envios nem a análise.
/// </summary>
public sealed class NotificacaoService(
    IAppDbContext db,
    IEnumerable<ICanalNotificacao> canais,
    IDirectorioUtilizadores directorio,
    IOptions<OpcoesNotificacoes> opcoes,
    TimeProvider relogio,
    ILogger<NotificacaoService> log)
{
    /// <summary>Envia o aviso do alerta e marca-o como notificado. Quem chama grava as alterações.</summary>
    public async Task NotificarAsync(Alerta alerta, ContextoAlerta contexto, CancellationToken ct)
    {
        var escalou = alerta.SeveridadeNotificada is not null; // já tinha sido avisado com severidade menor
        var envios = await EnviarAsync(alerta, await DestinosAsync(alerta, contexto.UnidadeId, ct),
            Assunto(alerta, contexto, escalou), Corpo(alerta, contexto, escalou), MensagemCurta(alerta, contexto, escalou), ct);

        if (envios == 0)
            log.LogWarning("Alerta {Alerta} sem destinatários configurados (secção Notificacoes:Destinatarios).", alerta.Id);

        alerta.MarcarNotificado();
    }

    /// <summary>
    /// RN-11: aviso de escalonamento de um alerta Crítico que ninguém reconheceu. Vai para os utilizadores do
    /// perfil desse degrau (Gestor ou Director) com acesso à unidade, por email, SMS e WhatsApp.
    /// Devolve quantos envios se fizeram. Quem chama marca o alerta como escalado e grava.
    /// </summary>
    public async Task<int> EscalarAsync(Alerta alerta, NivelEscalonamento nivel, ContextoAlerta contexto, TimeSpan semReconhecimento,
        CancellationToken ct)
    {
        var perfil = nivel == NivelEscalonamento.Director ? PerfilUtilizador.Director : PerfilUtilizador.Gestor;
        var pessoas = (await directorio.DestinatariosAsync(contexto.UnidadeId, [perfil], ct))
            .Concat(opcoes.Value.Destinatarios.Where(d => d.Perfil == perfil))
            .DistinctBy(d => (d.Email ?? d.Telefone ?? d.Nome).ToLowerInvariant())
            .ToList();
        var destinos = (from pessoa in pessoas from canal in canais select (pessoa, canal)).ToList();

        var espera = Formato.Duracao(semReconhecimento);
        var quem = perfil == PerfilUtilizador.Director ? "Director" : "Gestor";
        var assunto = $"[SiloWatch] ESCALONAMENTO — CRÍTICO sem reconhecimento há {espera} — Silo {contexto.Silo} ({contexto.Unidade}): " +
                      $"{Titulo(alerta.Regra)} no sensor {alerta.Sensor}";
        var corpo = $"Este alerta CRÍTICO está aberto há {espera} e ninguém o reconheceu. Por isso é enviado agora ao {quem} (RN-11).\n" +
                    "Reconheça-o no SiloWatch para parar o escalonamento.\n\n" + Corpo(alerta, contexto, escalou: false);
        var curto = $"SiloWatch ESCALONAMENTO: alerta CRÍTICO no silo {contexto.Silo} ({alerta.Sensor}) sem reconhecimento há {espera}. {alerta.Mensagem}";

        var envios = await EnviarAsync(alerta, destinos, assunto, corpo, curto, ct);
        if (envios == 0)
            log.LogWarning("Escalonamento do alerta {Alerta} para {Perfil}: nenhum utilizador com esse perfil na unidade.", alerta.Id, quem);
        return envios;
    }

    private async Task<int> EnviarAsync(Alerta alerta, List<(Destinatario Pessoa, ICanalNotificacao Canal)> destinos,
        string assunto, string corpo, string curto, CancellationToken ct)
    {
        var envios = 0;
        foreach (var (pessoa, canal) in destinos)
        {
            var destino = canal.UsaTelefone ? pessoa.Telefone : pessoa.Email;
            if (string.IsNullOrWhiteSpace(destino))
                continue;

            EstadoNotificacao estado;
            string? erro = null;
            try
            {
                estado = await canal.EnviarAsync(destino, assunto, canal.UsaTelefone ? curto : corpo, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                estado = EstadoNotificacao.Falhou;
                erro = ex.Message;
                log.LogWarning("Falhou o envio por {Canal} para {Destino}: {Erro}", canal.Nome, destino, ex.Message);
            }

            db.Notificacoes.Add(new Notificacao(alerta.Id, canal.Nome, destino, assunto, estado, erro, relogio.GetUtcNow()));
            envios++;
        }
        return envios;
    }

    private async Task<List<(Destinatario Pessoa, ICanalNotificacao Canal)>> DestinosAsync(Alerta alerta, Guid unidadeId, CancellationToken ct)
    {
        var perfis = alerta.Categoria == CategoriaAlerta.Tecnico
            ? new[] { PerfilUtilizador.Tecnico }
            : new[] { PerfilUtilizador.Gestor, PerfilUtilizador.Operador };
        var usarTelefone = alerta.Categoria == CategoriaAlerta.Operacional && alerta.Severidade == SeveridadeAlerta.Critico;

        // Utilizadores + extras da configuração, sem repetir o mesmo email.
        var pessoas = (await directorio.DestinatariosAsync(unidadeId, perfis, ct))
            .Concat(opcoes.Value.Destinatarios.Where(d => perfis.Contains(d.Perfil)))
            .DistinctBy(d => (d.Email ?? d.Telefone ?? d.Nome).ToLowerInvariant())
            .ToList();

        return (from pessoa in pessoas
                from canal in canais
                where !canal.UsaTelefone || usarTelefone
                select (pessoa, canal)).ToList();
    }

    // ---------- Textos (RF-18: explicação em linguagem simples) ----------

    public static string Titulo(RegraAnalise regra) => regra switch
    {
        RegraAnalise.TemperaturaAbsoluta => "temperatura elevada",
        RegraAnalise.VelocidadeSubida => "temperatura a subir depressa",
        RegraAnalise.ComparacaoVizinhos => "ponto quente localizado",
        _ => "sensor avariado"
    };

    private static string Severidade(Alerta a) =>
        a.Categoria == CategoriaAlerta.Tecnico ? "TÉCNICO"
        : a.Severidade == SeveridadeAlerta.Critico ? "CRÍTICO" : "ATENÇÃO";

    private static string Assunto(Alerta a, ContextoAlerta c, bool escalou) =>
        $"[SiloWatch] {(escalou ? "Passou a " : "")}{Severidade(a)} — Silo {c.Silo} ({c.Unidade}): {Titulo(a.Regra)} no sensor {a.Sensor}";

    private static string MensagemCurta(Alerta a, ContextoAlerta c, bool escalou) =>
        $"SiloWatch {Severidade(a)}{(escalou ? " (piorou)" : "")}: silo {c.Silo}, sensor {a.Sensor}. {a.Mensagem}";

    private string Corpo(Alerta a, ContextoAlerta c, bool escalou)
    {
        var texto = new StringBuilder();
        texto.AppendLine(escalou
            ? $"A situação piorou: o alerta passou a {Severidade(a)}."
            : $"Novo alerta de {Severidade(a)}.");
        texto.AppendLine();
        texto.AppendLine($"Unidade:  {c.Unidade}");
        texto.AppendLine($"Silo:     {c.Silo}");
        texto.AppendLine($"Sensor:   {a.Sensor}");
        texto.AppendLine($"Problema: {Titulo(a.Regra)}");
        texto.AppendLine();
        texto.AppendLine(a.Mensagem);
        texto.AppendLine();

        if (a.Temperatura is { } t) texto.AppendLine($"Temperatura actual:     {Formato.Graus(t)}");
        if (a.VelocidadeGrausDia is { } v) texto.AppendLine($"Velocidade de subida:   {Formato.Numero(v, 2)} °C/dia");
        if (a.DiasAteCritico is { } d) texto.AppendLine($"Dias até ao crítico:    {Formato.Numero(d)}");
        if (a.MediaVizinhos is { } m) texto.AppendLine($"Média dos vizinhos:     {Formato.Graus(m)}");
        texto.AppendLine($"Detectado em:           {Formato.DataHoraLuanda(a.CriadoEm)} (hora de Luanda)");
        if (c.ToneladasRisco > 0)
            texto.AppendLine($"Grão em risco (estimativa): {Formato.Numero((double)c.ToneladasRisco, 0)} t, cerca de {Formato.Kwanzas(c.ValorRiscoKz)}");
        texto.AppendLine();
        texto.AppendLine("O que fazer:");
        texto.AppendLine(Recomendacao(a.Regra));

        if (!string.IsNullOrWhiteSpace(opcoes.Value.UrlBase))
        {
            texto.AppendLine();
            texto.AppendLine($"Ver o alerta no SiloWatch: {opcoes.Value.UrlBase!.TrimEnd('/')}/alertas/{a.Id}");
        }

        texto.AppendLine();
        texto.AppendLine("O SiloWatch só lê dados e nunca comanda equipamentos. A decisão é sempre do operador.");
        return texto.ToString();
    }

    private static string Recomendacao(RegraAnalise regra) => regra switch
    {
        RegraAnalise.VelocidadeSubida =>
            "Reconheça o alerta e acompanhe este sensor. Considere arejar o silo nas próximas horas frescas e " +
            "secas, e inspeccionar a zona do cabo indicado. Agir agora, antes do limite crítico, evita perdas.",
        RegraAnalise.TemperaturaAbsoluta =>
            "Verifique o silo hoje. Areje se o ar exterior estiver mais fresco e seco do que o grão; " +
            "se a temperatura continuar a subir, considere transilar ou escoar este silo primeiro.",
        RegraAnalise.ComparacaoVizinhos =>
            "O aquecimento está concentrado num ponto. Inspeccione a zona deste cabo e nível: " +
            "costuma indicar humidade ou insectos localizados.",
        _ =>
            "Verifique a ligação e o estado do sensor. Enquanto estiver avariado, não entra nos cálculos de risco."
    };
}
