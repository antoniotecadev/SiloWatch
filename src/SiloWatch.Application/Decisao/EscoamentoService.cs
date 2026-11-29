using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Application.Acesso;
using SiloWatch.Domain.Decisao;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Decisao;

public sealed record PosicaoEscoamentoResposta(
    int Posicao, Guid SiloId, string Codigo, Guid UnidadeId, string Unidade, decimal StockToneladas, EstadoSilo Estado,
    int IndiceRisco, double? DiasAteCritico, double? HumidadeEntrada, DateTimeOffset? DataEntrada,
    decimal ToneladasRisco, decimal ValorRiscoKz, CriterioEscoamento Criterio, string Justificacao);

/// <summary>
/// RF-27 / HU-05: ordem de escoamento sugerida, com a justificação de cada posição (regras RN-08 no domínio).
/// Por unidade (o grão não muda de fábrica) ou, sem unidade, todas as que o utilizador vê.
/// </summary>
public sealed class EscoamentoService(IAppDbContext db, ControloAcesso acesso)
{
    public async Task<IReadOnlyList<PosicaoEscoamentoResposta>> OrdemAsync(Guid? unidadeId, CancellationToken ct)
    {
        var consulta = from s in db.Silos.AsNoTracking()
                       join u in db.Unidades on s.UnidadeId equals u.Id
                       join a in db.AnalisesSilo on s.Id equals a.SiloId into analises
                       from a in analises.DefaultIfEmpty()
                       select new { s.Id, s.Codigo, s.UnidadeId, Unidade = u.Nome, Analise = a };
        if (unidadeId is not null)
            consulta = consulta.Where(x => x.UnidadeId == unidadeId);
        if (await acesso.UnidadesPermitidasAsync(ct) is { } permitidas)
        {
            var lista = permitidas.ToList();
            consulta = consulta.Where(x => lista.Contains(x.UnidadeId));
        }
        var silos = await consulta.ToListAsync(ct);
        var ids = silos.Select(s => s.Id).ToList();

        // Stock, humidade média pesada e lote mais antigo, por silo, a partir dos lotes activos.
        var lotes = await db.Lotes.AsNoTracking()
            .Where(l => ids.Contains(l.SiloId) && l.Estado == EstadoLote.Activo && l.ToneladasActuais > 0)
            .Select(l => new { l.SiloId, l.ToneladasActuais, l.HumidadeEntrada, l.DataEntrada })
            .ToListAsync(ct);
        var porSilo = lotes.GroupBy(l => l.SiloId).ToDictionary(g => g.Key, g => new
        {
            Stock = g.Sum(l => l.ToneladasActuais),
            Humidade = (double)(g.Sum(l => (decimal)l.HumidadeEntrada * l.ToneladasActuais) / g.Sum(l => l.ToneladasActuais)),
            Entrada = g.Min(l => l.DataEntrada)
        });

        var candidatos = silos
            .Where(s => porSilo.ContainsKey(s.Id))
            .Select(s =>
            {
                var l = porSilo[s.Id];
                return new SiloParaEscoamento(s.Id, s.Codigo, s.Unidade, l.Stock, s.Analise?.IndiceRisco ?? 0,
                    s.Analise?.DiasAteCritico, Math.Round(l.Humidade, 1), l.Entrada,
                    s.Analise?.ToneladasRisco ?? 0, s.Analise?.ValorRiscoKz ?? 0, s.Analise?.Problema);
            });

        var info = silos.ToDictionary(s => s.Id);
        return OrdemEscoamento.Calcular(candidatos).Select(p => new PosicaoEscoamentoResposta(
                p.Posicao, p.Silo.SiloId, p.Silo.Codigo, info[p.Silo.SiloId].UnidadeId, p.Silo.Unidade, p.Silo.StockToneladas,
                info[p.Silo.SiloId].Analise?.Estado ?? EstadoSilo.SemDados, p.Silo.IndiceRisco, p.Silo.DiasAteCritico,
                p.Silo.HumidadeEntrada, p.Silo.DataEntrada, p.Silo.ToneladasRisco, p.Silo.ValorRiscoKz, p.Criterio, p.Justificacao))
            .ToList();
    }
}
