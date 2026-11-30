using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Domain.Decisao;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Meteorologia;

/// <summary>A previsão de uma unidade, com a fonte e a idade (o ecrã mostra-as sempre).</summary>
public sealed record PrevisaoUnidade(
    Guid UnidadeId, string Fonte, DateTimeOffset? ObtidaEm, bool EmCache, HoraPrevisao? Agora, IReadOnlyList<HoraPrevisao> Proximas48h);

/// <summary>
/// RF-23: meteorologia de cada unidade, actual e prevista para 48 h.
/// - Guarda tudo na tabela LeiturasExteriores (cache). Só volta a pedir ao fornecedor se a previsão tiver
///   mais de 1 h, ou se a fonte escolhida mudou.
/// - Se o serviço real falhar, usa a última previsão guardada; se não houver nenhuma, usa a de demonstração
///   como reserva (risco "API de meteorologia indisponível", secção 11).
/// </summary>
public sealed class MeteorologiaService(
    IAppDbContext db,
    IEnumerable<IFornecedorMeteorologia> fornecedores,
    PreferenciaMeteorologia preferencia,
    TimeProvider relogio,
    ILogger<MeteorologiaService> log)
{
    public static readonly TimeSpan IdadeMaxima = TimeSpan.FromHours(1);

    /// <summary>Depois de uma falha, espera isto antes de tentar o serviço real outra vez (sem internet, as páginas não ficam lentas).</summary>
    public static readonly TimeSpan EsperaAposFalha = TimeSpan.FromMinutes(10);
    private static readonly ConcurrentDictionary<Guid, DateTimeOffset> UltimaFalha = new();

    public async Task<PrevisaoUnidade?> ObterAsync(Guid unidadeId, CancellationToken ct)
    {
        var unidade = await db.Unidades.AsNoTracking().FirstOrDefaultAsync(u => u.Id == unidadeId, ct);
        if (unidade is null)
            return null;

        var agora = relogio.GetUtcNow();
        var horaActual = new DateTimeOffset(agora.UtcTicks - agora.UtcTicks % TimeSpan.TicksPerHour, TimeSpan.Zero);
        var guardadas = await LerAsync(unidadeId, horaActual, ct);

        var nomePreferido = Fornecedor(preferencia.Fonte).Nome;
        var desactualizada = guardadas.Count < 48 || guardadas.Any(l => agora - l.ObtidaEm > IdadeMaxima)
                             || guardadas.Any(l => !l.Fonte.StartsWith(nomePreferido, StringComparison.Ordinal));
        var emCache = false;
        if (desactualizada && UltimaFalha.TryGetValue(unidadeId, out var falha) && agora - falha < EsperaAposFalha && guardadas.Count > 0)
            desactualizada = false;
        if (desactualizada)
        {
            emCache = !await ActualizarAsync(unidade, agora, ct) && guardadas.Count > 0;
            guardadas = await LerAsync(unidadeId, horaActual, ct);
        }

        var horas = guardadas.Select(l => new HoraPrevisao(l.DataHora, l.Temperatura, l.HumidadeRelativa, l.PrecipitacaoMm, l.ProbabilidadeChuva)).ToList();
        return new PrevisaoUnidade(unidadeId,
            guardadas.FirstOrDefault()?.Fonte ?? "sem dados",
            guardadas.Count > 0 ? guardadas.Min(l => l.ObtidaEm) : null,
            emCache,
            horas.FirstOrDefault(h => h.Hora == horaActual),
            horas);
    }

    /// <summary>Pede a previsão ao fornecedor escolhido e guarda-a. Devolve false se teve de recorrer a reserva.</summary>
    public async Task<bool> ActualizarAsync(Unidade unidade, DateTimeOffset agora, CancellationToken ct)
    {
        var fornecedor = Fornecedor(preferencia.Fonte);
        IReadOnlyList<HoraPrevisao> horas;
        string fonte;
        var sucesso = true;
        try
        {
            horas = await fornecedor.ObterAsync(unidade.Latitude, unidade.Longitude, ct);
            fonte = fornecedor.Nome;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            sucesso = false;
            UltimaFalha[unidade.Id] = agora;
            log.LogWarning("Meteorologia de {Unidade} indisponível em {Fonte}: {Erro}", unidade.Nome, fornecedor.Nome, ex.Message);

            // Se já há uma previsão guardada para as próximas horas, fica essa (cache).
            if (await db.LeiturasExteriores.AnyAsync(l => l.UnidadeId == unidade.Id && l.DataHora >= agora, ct))
                return false;

            var reserva = Fornecedor(FonteMeteorologia.Demonstracao);
            horas = await reserva.ObterAsync(unidade.Latitude, unidade.Longitude, ct);
            fonte = $"{reserva.Nome} (reserva: {fornecedor.Nome} indisponível)";
        }

        if (horas.Count == 0)
            return false;

        // As horas já guardadas no MESMO intervalo que o fornecedor devolveu (o Open-Meteo começa à meia-noite
        // UTC, por isso pode trazer horas com mais de 24 h): essas actualizam-se, as outras acrescentam-se.
        var normalizadas = horas
            .Select(h => h with { Hora = new DateTimeOffset(h.Hora.UtcTicks - h.Hora.UtcTicks % TimeSpan.TicksPerHour, TimeSpan.Zero) })
            .DistinctBy(h => h.Hora)
            .ToList();
        var primeira = normalizadas.Min(h => h.Hora);
        var ultima = normalizadas.Max(h => h.Hora);
        var existentes = await db.LeiturasExteriores
            .Where(l => l.UnidadeId == unidade.Id && l.DataHora >= primeira && l.DataHora <= ultima)
            .ToDictionaryAsync(l => l.DataHora, ct);
        foreach (var h in normalizadas)
        {
            var ePrevisao = h.Hora > agora;
            if (existentes.TryGetValue(h.Hora, out var existente))
                existente.Actualizar(h.Temperatura, h.HumidadeRelativa, h.PrecipitacaoMm, h.ProbabilidadeChuva, ePrevisao, fonte, agora);
            else
                db.LeiturasExteriores.Add(new LeituraExterior(unidade.Id, h.Hora, h.Temperatura, h.HumidadeRelativa,
                    h.PrecipitacaoMm, h.ProbabilidadeChuva, ePrevisao, fonte, agora));
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            // Raro: outro pedido (ou o MeteorologiaWorker) guardou a mesma previsão ao mesmo tempo. Fica a dele.
            log.LogInformation("Previsão de {Unidade} já actualizada por outro pedido ({Erro}).", unidade.Nome, ex.InnerException?.Message ?? ex.Message);
            foreach (var entrada in db.LeiturasExteriores.Local.ToList())
                db.LeiturasExteriores.Entry(entrada).State = EntityState.Detached;
        }
        if (sucesso) UltimaFalha.TryRemove(unidade.Id, out _);
        return sucesso;
    }

    private Task<List<LeituraExterior>> LerAsync(Guid unidadeId, DateTimeOffset desde, CancellationToken ct) =>
        db.LeiturasExteriores.AsNoTracking()
            .Where(l => l.UnidadeId == unidadeId && l.DataHora >= desde && l.DataHora < desde.Add(Arejamento.Horizonte))
            .OrderBy(l => l.DataHora)
            .ToListAsync(ct);

    private IFornecedorMeteorologia Fornecedor(FonteMeteorologia fonte) =>
        fonte == FonteMeteorologia.Demonstracao
            ? fornecedores.First(f => f.Nome == PrevisaoDemonstracao.NomeFonte)
            : fornecedores.FirstOrDefault(f => f.Nome != PrevisaoDemonstracao.NomeFonte)
              ?? fornecedores.First(f => f.Nome == PrevisaoDemonstracao.NomeFonte);
}
