using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Application.Analise;
using SiloWatch.Application.Meteorologia;
using SiloWatch.Domain.Analise;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Decisao;
using SiloWatch.Domain.Entidades;
using SiloWatch.Domain.Parametros;

namespace SiloWatch.Application.Decisao;

// Pedidos
public sealed record DecidirArejamentoPedido(DateTimeOffset Inicio, DateTimeOffset Fim, double EnergiaKWh, bool Aceitar, string? Nota);

// Respostas
public sealed record HoraMeteo(DateTimeOffset Hora, double Temperatura, double HumidadeRelativa, double PrecipitacaoMm, int? ProbabilidadeChuva, bool Chuva);

public sealed record DecisaoArejamentoResposta(
    Guid Id, DateTimeOffset Inicio, DateTimeOffset Fim, double EnergiaKWh, EstadoDecisaoArejamento Estado,
    string RegistadaPor, DateTimeOffset RegistadaEm, string? ExecutadaPor, DateTimeOffset? ExecutadaEm, string? Nota);

public sealed record ArejamentoSiloResposta(
    Guid SiloId, string Codigo, EstadoSilo Estado, int IndiceRisco, double PotenciaKw, double? TemperaturaGrao,
    double DeltaTMinimo, double HumidadeMaxima, IReadOnlyList<JanelaArejamento> Janelas, JanelaArejamento? Recomendada,
    string Explicacao, IReadOnlyList<DateTimeOffset> HorasFavoraveis, IReadOnlyList<DecisaoArejamentoResposta> Decisoes);

public sealed record ArejamentoUnidadeResposta(
    Guid UnidadeId, string Unidade, string Fonte, DateTimeOffset? ObtidaEm, bool EmCache, HoraMeteo? Agora,
    IReadOnlyList<HoraMeteo> Previsao, IReadOnlyList<ArejamentoSiloResposta> Silos);

/// <summary>
/// RF-24 e RF-25 / HU-04: janelas de arejamento por silo nas próximas 48 h, com horas e energia, a partir da
/// meteorologia da unidade e da temperatura média do grão (último resultado do motor). Silos com maior
/// índice de risco primeiro (RN-06). Regista também a decisão sobre cada recomendação.
/// </summary>
public sealed class ArejamentoService(IAppDbContext db, MeteorologiaService meteorologia, TimeProvider relogio)
{
    public async Task<ArejamentoUnidadeResposta?> RecomendarUnidadeAsync(Guid unidadeId, CancellationToken ct) =>
        await RecomendarAsync(unidadeId, null, ct);

    public async Task<ArejamentoUnidadeResposta?> RecomendarSiloAsync(Guid siloId, CancellationToken ct)
    {
        var unidadeId = await db.Silos.Where(s => s.Id == siloId).Select(s => (Guid?)s.UnidadeId).FirstOrDefaultAsync(ct);
        return unidadeId is null ? null : await RecomendarAsync(unidadeId.Value, siloId, ct);
    }

    public async Task<DecisaoArejamentoResposta?> DecidirAsync(Guid siloId, DecidirArejamentoPedido pedido, string utilizador, CancellationToken ct)
    {
        if (!await db.Silos.AnyAsync(s => s.Id == siloId, ct))
            return null;

        var agora = relogio.GetUtcNow();
        var decisao = pedido.Aceitar
            ? DecisaoArejamento.Aceitar(siloId, pedido.Inicio, pedido.Fim, pedido.EnergiaKWh, utilizador, pedido.Nota, agora)
            : DecisaoArejamento.Rejeitar(siloId, pedido.Inicio, pedido.Fim, pedido.EnergiaKWh, utilizador, pedido.Nota, agora);
        db.DecisoesArejamento.Add(decisao);
        await db.SaveChangesAsync(ct);
        return Resposta(decisao);
    }

    public async Task<DecisaoArejamentoResposta?> MarcarExecutadaAsync(Guid siloId, Guid decisaoId, string utilizador, CancellationToken ct)
    {
        var decisao = await db.DecisoesArejamento.FirstOrDefaultAsync(d => d.Id == decisaoId && d.SiloId == siloId, ct);
        if (decisao is null)
            return null;

        decisao.MarcarExecutada(utilizador, relogio.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Resposta(decisao);
    }

    private async Task<ArejamentoUnidadeResposta?> RecomendarAsync(Guid unidadeId, Guid? soSilo, CancellationToken ct)
    {
        var previsao = await meteorologia.ObterAsync(unidadeId, ct);
        if (previsao is null)
            return null;

        var unidade = await db.Unidades.AsNoTracking().FirstAsync(u => u.Id == unidadeId, ct);
        var silos = await db.Silos.AsNoTracking()
            .Include(s => s.TipoGrao)
            .Include(s => s.Parametros)
            .Where(s => s.UnidadeId == unidadeId && (soSilo == null || s.Id == soSilo))
            .ToListAsync(ct);
        var ids = silos.Select(s => s.Id).ToList();
        var analises = await db.AnalisesSilo.AsNoTracking().Where(a => ids.Contains(a.SiloId)).ToDictionaryAsync(a => a.SiloId, ct);
        var desde = relogio.GetUtcNow().AddDays(-7);
        var decisoes = await db.DecisoesArejamento.AsNoTracking()
            .Where(d => ids.Contains(d.SiloId) && d.RegistadaEm >= desde)
            .OrderByDescending(d => d.RegistadaEm)
            .ToListAsync(ct);

        var agora = relogio.GetUtcNow();
        var resultados = silos.Select(s =>
            {
                analises.TryGetValue(s.Id, out var analise);
                var parametros = Parametros(s);
                var r = Arejamento.Calcular(TemperaturaMediaGrao(analise), previsao.Proximas48h, parametros, s.PotenciaVentiladoresKw, agora);
                return new ArejamentoSiloResposta(
                    s.Id, s.Codigo, analise?.Estado ?? EstadoSilo.SemDados, analise?.IndiceRisco ?? 0, s.PotenciaVentiladoresKw,
                    r.TemperaturaGrao is { } t ? Math.Round(t, 1) : null, parametros.DeltaTMinimoArejamento, parametros.HumidadeMaximaArejamento,
                    r.Janelas, r.Recomendada, r.Explicacao,
                    r.Horas.Where(h => h.Favoravel).Select(h => h.Hora).ToList(),
                    decisoes.Where(d => d.SiloId == s.Id).Take(5).Select(Resposta).ToList());
            })
            // RN-06: os silos com maior índice de risco aparecem primeiro.
            .OrderByDescending(s => s.IndiceRisco)
            .ThenBy(s => s.Codigo)
            .ToList();

        static HoraMeteo Meteo(HoraPrevisao h) =>
            new(h.Hora, h.Temperatura, h.HumidadeRelativa, h.PrecipitacaoMm, h.ProbabilidadeChuva, Arejamento.HaChuva(h));

        return new ArejamentoUnidadeResposta(unidadeId, unidade.Nome, previsao.Fonte, previsao.ObtidaEm, previsao.EmCache,
            previsao.Agora is { } a ? Meteo(a) : null, previsao.Proximas48h.Select(Meteo).ToList(), resultados);
    }

    /// <summary>Temperatura média do grão: média dos sensores válidos na última análise.</summary>
    private static double? TemperaturaMediaGrao(AnaliseSilo? analise)
    {
        if (analise is null)
            return null;
        var sensores = JsonSerializer.Deserialize<List<ResultadoSensor>>(analise.SensoresJson, AnaliseService.OpcoesJson) ?? [];
        var temperaturas = sensores.Where(s => s.Valido && s.Temperatura is not null).Select(s => s.Temperatura!.Value).ToList();
        return temperaturas.Count == 0 ? null : temperaturas.Average();
    }

    private static ParametrosAnalise Parametros(Silo silo)
    {
        var doTipoGrao = silo.TipoGrao?.Parametros ?? new ParametrosAnalise();
        try { return silo.ParametrosEfectivos(doTipoGrao); }
        catch (DomainException) { return doTipoGrao; }
    }

    private static DecisaoArejamentoResposta Resposta(DecisaoArejamento d) =>
        new(d.Id, d.Inicio, d.Fim, d.EnergiaKWh, d.Estado, d.RegistadaPor, d.RegistadaEm, d.ExecutadaPor, d.ExecutadaEm, d.Nota);
}
