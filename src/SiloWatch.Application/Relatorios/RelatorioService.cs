using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Application.Acesso;
using SiloWatch.Application.Analise;
using SiloWatch.Application.Decisao;
using SiloWatch.Application.Demonstracao;
using SiloWatch.Application.Notificacoes;
using SiloWatch.Application.Painel;
using SiloWatch.Domain.Analise;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;
using SiloWatch.Domain.Parametros;

namespace SiloWatch.Application.Relatorios;

// ---------- O conteúdo do relatório (o PDF é desenhado na Infrastructure a partir disto) ----------

public sealed record ResumoRelatorio(
    EstadoSilo Estado, int IndiceRisco, double? DiasAteCritico, decimal ToneladasRisco, decimal ValorRiscoKz,
    int Alertas, int AlertasCriticos, int AlertasResolvidos, int AlertasEscalados,
    double? TemperaturaMedia, double? TemperaturaMaxima, string? SensorMaisQuente, string Frase);

public sealed record PontoTemperaturaSilo(DateTimeOffset Hora, double Media, double Maxima);

public sealed record SensorDestaque(string Endereco, double Maxima, double? VelocidadeGrausDia, EstadoSensor Estado);

public sealed record AlertaRelatorio(
    DateTimeOffset CriadoEm, string Sensor, string Problema, SeveridadeAlerta Severidade, CategoriaAlerta Categoria,
    EstadoAlerta Estado, string? ReconhecidoPor, DateTimeOffset? ReconhecidoEm, string? Resolucao, NivelEscalonamento Escalonamento);

public sealed record AccaoRelatorio(DateTimeOffset DataHora, string Tipo, string Descricao, string Quem);

public sealed record ArejamentoRelatorio(
    int Aceites, int Executadas, int Rejeitadas, double HorasExecutadas, double EnergiaExecutadaKWh,
    string? ProximaJanela, string? Fonte);

public sealed record MovimentoRelatorio(DateTimeOffset DataHora, string Tipo, decimal Toneladas, string Detalhe);

public sealed record StockRelatorio(
    decimal Inicial, decimal Entradas, decimal Saidas, decimal Final, decimal CapacidadeToneladas, decimal PrecoMedioKz,
    IReadOnlyList<MovimentoRelatorio> Movimentos, int? PosicaoEscoamento, int? SilosNaOrdem, string? JustificacaoEscoamento);

public sealed record SensorAvariadoRelatorio(string Sensor, DateTimeOffset Desde, string Motivo, bool Resolvido);

/// <summary>Tudo o que o relatório semanal de um silo mostra (RF-32).</summary>
public sealed record RelatorioSemanal(
    Guid SiloId, string Silo, string Unidade, string Cliente, string TipoGrao,
    DateTimeOffset Desde, DateTimeOffset Ate, DateTimeOffset GeradoEm, string GeradoPor,
    LimitesSilo Limites, ResumoRelatorio Resumo,
    IReadOnlyList<PontoTemperaturaSilo> Temperaturas, IReadOnlyList<SensorDestaque> SensoresMaisQuentes,
    IReadOnlyList<AlertaRelatorio> Alertas, IReadOnlyList<AccaoRelatorio> Accoes,
    ArejamentoRelatorio Arejamento, StockRelatorio Stock, IReadOnlyList<SensorAvariadoRelatorio> SensoresAvariados);

/// <summary>Desenha o PDF (implementado na Infrastructure com a QuestPDF).</summary>
public interface IGeradorRelatorioPdf
{
    byte[] Gerar(RelatorioSemanal relatorio);
}

/// <summary>
/// RF-32: relatório semanal de um silo — resumo, temperatura, alertas, acções, arejamento, stock e risco.
/// Junta dados que já existem; não calcula regras novas. O período é de 7 dias: os últimos 7 dias por omissão,
/// ou a semana que começa na segunda-feira da data indicada.
/// </summary>
public sealed class RelatorioService(
    IAppDbContext db,
    ArejamentoService arejamento,
    EscoamentoService escoamento,
    IUtilizadorActual utilizador,
    TimeProvider relogio)
{
    public static readonly TimeSpan Periodo = TimeSpan.FromDays(7);

    /// <summary>Devolve null se o silo não existe.</summary>
    public async Task<RelatorioSemanal?> GerarAsync(Guid siloId, DateOnly? semana, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var silo = await db.Silos.AsNoTracking()
            .Include(s => s.Unidade).ThenInclude(u => u!.Cliente)
            .Include(s => s.TipoGrao)
            .Include(s => s.Parametros)
            .Include(s => s.Cabos).ThenInclude(c => c.Sensores)
            .Include(s => s.Lotes).ThenInclude(l => l.Movimentos)
            .FirstOrDefaultAsync(s => s.Id == siloId, ct);
        if (silo is null)
            return null;

        var (desde, ate) = PeriodoDe(semana, agora);
        var parametros = Parametros(silo);
        var sensores = silo.Cabos.SelectMany(c => c.Sensores).ToDictionary(s => s.Id);
        var analise = await db.AnalisesSilo.AsNoTracking().FirstOrDefaultAsync(a => a.SiloId == siloId, ct);
        var resultadoSensores = analise is null ? []
            : JsonSerializer.Deserialize<List<ResultadoSensor>>(analise.SensoresJson, AnaliseService.OpcoesJson) ?? [];

        // ---- Temperatura: média e máxima do silo, hora a hora (sem valores fisicamente impossíveis) ----
        var leituras = await (
                from l in db.Leituras.AsNoTracking()
                join s in db.Sensores on l.SensorId equals s.Id
                join c in db.Cabos on s.CaboId equals c.Id
                where c.SiloId == siloId && l.DataHora >= desde && l.DataHora <= ate && l.Qualidade != QualidadeLeitura.Ma
                      && l.Valor >= parametros.FaixaMinima && l.Valor <= parametros.FaixaMaxima
                select new { l.SensorId, l.DataHora, l.Valor })
            .ToListAsync(ct);

        var temperaturas = leituras
            .GroupBy(l => new DateTimeOffset(l.DataHora.UtcTicks - l.DataHora.UtcTicks % TimeSpan.TicksPerHour, TimeSpan.Zero))
            .OrderBy(g => g.Key)
            .Select(g => new PontoTemperaturaSilo(g.Key, Math.Round(g.Average(l => l.Valor), 2), Math.Round(g.Max(l => l.Valor), 2)))
            .ToList();

        var porSensor = resultadoSensores.ToDictionary(r => r.SensorId);
        var maisQuentes = leituras
            .GroupBy(l => l.SensorId)
            .Select(g => new { g.Key, Maxima = g.Max(l => l.Valor) })
            .OrderByDescending(x => x.Maxima)
            .Take(5)
            .Select(x => new SensorDestaque(
                sensores.TryGetValue(x.Key, out var s) ? s.Endereco : "?", Math.Round(x.Maxima, 2),
                porSensor.TryGetValue(x.Key, out var r) ? r.VelocidadeGrausDia : null,
                porSensor.TryGetValue(x.Key, out var r2) ? r2.Estado : EstadoSensor.SemDados))
            .ToList();

        // ---- Alertas do período: abertos em algum momento entre "desde" e "ate" ----
        var alertas = await db.Alertas.AsNoTracking()
            .Where(a => a.SiloId == siloId && a.CriadoEm <= ate && (a.ResolvidoEm == null || a.ResolvidoEm >= desde))
            .OrderBy(a => a.CriadoEm)
            .ToListAsync(ct);

        var alertasRelatorio = alertas.Select(a => new AlertaRelatorio(
                a.CriadoEm, a.Sensor, NotificacaoService.Titulo(a.Regra), a.Severidade, a.Categoria, a.Estado,
                a.ReconhecidoPor, a.ReconhecidoEm,
                a.ResolvidoEm is null ? null
                    : a.ResolvidoPor == DemonstracaoService.NomeUtilizador ? "Encerrado ao repor a demonstração"
                    : $"{(a.Accao is { } ac ? NomeAccao(ac) + ": " : "")}{a.AccaoDescricao} ({a.ResolvidoPor}, {Formato.DataHoraLuanda(a.ResolvidoEm.Value)})",
                a.NivelEscalonamento))
            .ToList();

        var avariados = alertas
            .Where(a => a.Regra == RegraAnalise.SensorAvariado)
            .Select(a => new SensorAvariadoRelatorio(a.Sensor, a.CriadoEm, a.Mensagem, a.Estado == EstadoAlerta.Resolvido))
            .ToList();

        // ---- Acções: alertas resolvidos e decisões de arejamento no período ----
        var decisoes = await db.DecisoesArejamento.AsNoTracking()
            .Where(d => d.SiloId == siloId && ((d.RegistadaEm >= desde && d.RegistadaEm <= ate) || (d.ExecutadaEm >= desde && d.ExecutadaEm <= ate)))
            .ToListAsync(ct);

        // Os alertas encerrados pela reposição da demonstração ficam numa só linha (não são acções reais).
        var daDemonstracao = alertas
            .Where(a => a.ResolvidoEm >= desde && a.ResolvidoEm <= ate && a.ResolvidoPor == DemonstracaoService.NomeUtilizador)
            .ToList();
        var accoes = alertas
            .Where(a => a.ResolvidoEm >= desde && a.ResolvidoEm <= ate && a.ResolvidoPor != DemonstracaoService.NomeUtilizador)
            .Select(a => new AccaoRelatorio(a.ResolvidoEm!.Value, a.Accao is { } ac ? NomeAccao(ac) : "Resolução automática",
                $"Alerta {NotificacaoService.Titulo(a.Regra)} no {a.Sensor}: {a.AccaoDescricao}", a.ResolvidoPor ?? ""))
            .Concat(decisoes.Select(d => new AccaoRelatorio(
                d.Estado == EstadoDecisaoArejamento.Executada && d.ExecutadaEm is { } ex ? ex : d.RegistadaEm,
                d.Estado switch
                {
                    EstadoDecisaoArejamento.Executada => "Arejamento executado",
                    EstadoDecisaoArejamento.Aceite => "Arejamento aceite",
                    _ => "Arejamento rejeitado"
                },
                $"{Formato.DataHoraLuanda(d.Inicio)} a {Formato.HoraLuanda(d.Fim)}, {Formato.Numero(d.EnergiaKWh, 0)} kWh" + (d.Nota is null ? "" : $" ({d.Nota})"),
                d.ExecutadaPor ?? d.RegistadaPor)))
            .Concat(daDemonstracao.Count == 0 ? [] :
            [
                new AccaoRelatorio(daDemonstracao.Max(a => a.ResolvidoEm!.Value), "Demonstração",
                    $"{daDemonstracao.Count} alerta(s) encerrado(s) ao repor o cenário de demonstração.", DemonstracaoService.NomeUtilizador)
            ])
            .OrderBy(a => a.DataHora)
            .ToList();

        var executadas = decisoes.Where(d => d.Estado == EstadoDecisaoArejamento.Executada).ToList();
        string? proximaJanela = null, fonte = null;
        if (agora - ate < TimeSpan.FromHours(1))
        {
            // Só faz sentido mostrar a recomendação actual num relatório que acaba agora.
            var recomendacao = await arejamento.RecomendarSiloAsync(siloId, ct);
            proximaJanela = recomendacao?.Silos.FirstOrDefault()?.Explicacao;
            fonte = recomendacao?.Fonte;
        }
        var arejamentoRelatorio = new ArejamentoRelatorio(
            decisoes.Count(d => d.Estado == EstadoDecisaoArejamento.Aceite) + executadas.Count,
            executadas.Count,
            decisoes.Count(d => d.Estado == EstadoDecisaoArejamento.Rejeitada),
            Math.Round(executadas.Sum(d => (d.Fim - d.Inicio).TotalHours), 1),
            Math.Round(executadas.Sum(d => d.EnergiaKWh), 0),
            proximaJanela, fonte);

        // ---- Stock: no início e no fim do período, com as entradas e saídas pelo meio ----
        decimal StockEm(DateTimeOffset t) =>
            silo.Lotes.Where(l => l.DataEntrada <= t).Sum(l => l.ToneladasEntrada)
            - silo.Lotes.SelectMany(l => l.Movimentos).Where(m => m.DataHora <= t).Sum(m => m.Toneladas);

        var movimentos = silo.Lotes
            .Where(l => l.DataEntrada > desde && l.DataEntrada <= ate)
            .Select(l => new MovimentoRelatorio(l.DataEntrada, "Entrada", l.ToneladasEntrada,
                $"{l.Origem ?? "origem não indicada"}, {Formato.Numero(l.HumidadeEntrada)}% humidade, {Formato.Kwanzas(l.PrecoToneladaKz)}/t"))
            .Concat(silo.Lotes.SelectMany(l => l.Movimentos)
                .Where(m => m.DataHora > desde && m.DataHora <= ate)
                .Select(m => new MovimentoRelatorio(m.DataHora, "Saída", m.Toneladas, m.Destino)))
            .OrderBy(m => m.DataHora)
            .ToList();

        int? posicao = null, total = null;
        string? justificacao = null;
        if (agora - ate < TimeSpan.FromHours(1))
        {
            var ordem = await escoamento.OrdemAsync(silo.UnidadeId, ct);
            var minha = ordem.FirstOrDefault(p => p.SiloId == siloId);
            (posicao, total, justificacao) = (minha?.Posicao, ordem.Count, minha?.Justificacao);
        }

        var stock = new StockRelatorio(
            StockEm(desde),
            movimentos.Where(m => m.Tipo == "Entrada").Sum(m => m.Toneladas),
            movimentos.Where(m => m.Tipo == "Saída").Sum(m => m.Toneladas),
            StockEm(ate),
            silo.CapacidadeToneladas,
            Math.Round(silo.PrecoMedioToneladaKz, 0),
            movimentos, posicao, total, justificacao);

        // ---- Resumo ----
        var maxima = maisQuentes.FirstOrDefault();
        var resumo = new ResumoRelatorio(
            analise?.Estado ?? EstadoSilo.SemDados, analise?.IndiceRisco ?? 0, analise?.DiasAteCritico,
            analise?.ToneladasRisco ?? 0, analise?.ValorRiscoKz ?? 0,
            alertas.Count, alertas.Count(a => a.Severidade == SeveridadeAlerta.Critico),
            alertas.Count(a => a.Estado == EstadoAlerta.Resolvido),
            alertas.Count(a => a.NivelEscalonamento != NivelEscalonamento.Nenhum),
            temperaturas.Count == 0 ? null : Math.Round(temperaturas.Average(t => t.Media), 1),
            maxima?.Maxima, maxima?.Endereco,
            Frase(alertas, maxima, analise, executadas.Count, arejamentoRelatorio));

        return new RelatorioSemanal(
            silo.Id, silo.Codigo, silo.Unidade?.Nome ?? "", silo.Unidade?.Cliente?.Nome ?? "", silo.TipoGrao?.Nome ?? "",
            desde, ate, agora, utilizador.EhSistema ? "SiloWatch" : utilizador.Nome,
            LimitesSilo.De(parametros), resumo, temperaturas, maisQuentes, alertasRelatorio, accoes,
            arejamentoRelatorio, stock, avariados);
    }

    /// <summary>Últimos 7 dias, ou a semana (segunda a domingo, hora de Luanda) que contém a data indicada.</summary>
    public static (DateTimeOffset Desde, DateTimeOffset Ate) PeriodoDe(DateOnly? semana, DateTimeOffset agora)
    {
        if (semana is not { } dia)
            return (agora - Periodo, agora);

        var segunda = dia.AddDays(-(((int)dia.DayOfWeek + 6) % 7));
        var desde = new DateTimeOffset(segunda.ToDateTime(TimeOnly.MinValue), Formato.FusoLuanda).ToUniversalTime();
        var ate = desde + Periodo;
        return (desde, ate > agora ? agora : ate);
    }

    private static string Frase(List<Alerta> alertas, SensorDestaque? maxima, AnaliseSilo? analise, int arejamentos, ArejamentoRelatorio a)
    {
        var partes = new List<string>();
        var criticos = alertas.Count(x => x.Severidade == SeveridadeAlerta.Critico && x.Categoria == CategoriaAlerta.Operacional);
        var operacionais = alertas.Count(x => x.Categoria == CategoriaAlerta.Operacional);
        var tecnicos = alertas.Count(x => x.Categoria == CategoriaAlerta.Tecnico);

        partes.Add(operacionais == 0
            ? "Semana sem alertas de temperatura: o grão manteve-se estável."
            : criticos > 0
                ? $"Semana com {operacionais} alerta(s) de temperatura, {criticos} crítico(s)."
                : $"Semana com {operacionais} alerta(s) de atenção, detectados antes do limite crítico.");
        if (maxima is not null)
            partes.Add($"Temperatura máxima registada: {Formato.Graus(maxima.Maxima)} no sensor {maxima.Endereco}.");
        if (analise?.Problema is { } problema)
            partes.Add($"No fim do período: {problema}.");
        if (analise is { ValorRiscoKz: > 0 })
            partes.Add($"Valor em risco (estimativa): {Formato.Kwanzas(analise.ValorRiscoKz)}.");
        if (arejamentos > 0)
            partes.Add($"Arejamentos executados: {arejamentos} ({Formato.Numero(a.HorasExecutadas)} h, {Formato.Numero(a.EnergiaExecutadaKWh, 0)} kWh).");
        if (tecnicos > 0)
            partes.Add($"{tecnicos} alerta(s) técnico(s) de sensores avariados.");
        return string.Join(" ", partes);
    }

    private static string NomeAccao(TipoAccao accao) => accao switch
    {
        TipoAccao.Arejamento => "Arejamento",
        TipoAccao.Transilagem => "Transilagem",
        TipoAccao.Escoamento => "Escoamento",
        TipoAccao.Inspeccao => "Inspecção",
        _ => "Outra acção"
    };

    private static ParametrosAnalise Parametros(Silo silo)
    {
        var doTipoGrao = silo.TipoGrao?.Parametros ?? new ParametrosAnalise();
        try { return silo.ParametrosEfectivos(doTipoGrao); }
        catch (DomainException) { return doTipoGrao; }
    }
}
