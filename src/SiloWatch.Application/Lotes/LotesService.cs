using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Application.Analise;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Lotes;

// Pedidos
public sealed record RegistarEntradaPedido(
    DateTimeOffset? DataEntrada, decimal Toneladas, double HumidadeEntrada, double Impurezas, string? Origem, decimal PrecoToneladaKz);

public sealed record RegistarSaidaPedido(decimal Toneladas, string Destino, DateTimeOffset? DataHora);

// Respostas
public sealed record MovimentoResposta(DateTimeOffset DataHora, decimal Toneladas, string Destino);

public sealed record LoteResposta(
    Guid Id, DateTimeOffset DataEntrada, decimal ToneladasEntrada, decimal ToneladasActuais, double HumidadeEntrada,
    double Impurezas, string? Origem, decimal PrecoToneladaKz, EstadoLote Estado, IReadOnlyList<MovimentoResposta> Movimentos);

public sealed record StockSiloResposta(
    Guid SiloId, string Codigo, decimal CapacidadeToneladas, decimal StockToneladas, decimal CapacidadeLivreToneladas,
    decimal PrecoMedioToneladaKz, decimal ValorStockKz, double? HumidadeEntradaMedia, DateTimeOffset? DataEntradaMaisAntiga,
    IReadOnlyList<LoteResposta> Lotes);

/// <summary>
/// Lotes e stock (RF-12, RF-13, HU-07). As regras (capacidade livre, FIFO) estão no Silo; aqui só se carrega,
/// grava e pede uma nova análise, para o valor em risco se actualizar logo (HU-07).
/// </summary>
public sealed class LotesService(IAppDbContext db, FilaAnalise filaAnalise, TimeProvider relogio)
{
    public async Task<StockSiloResposta?> ObterAsync(Guid siloId, CancellationToken ct)
    {
        var silo = await CarregarAsync(siloId, comRastreio: false, ct);
        return silo is null ? null : Resposta(silo);
    }

    public async Task<StockSiloResposta?> RegistarEntradaAsync(Guid siloId, RegistarEntradaPedido pedido, CancellationToken ct)
    {
        var silo = await CarregarAsync(siloId, comRastreio: true, ct);
        if (silo is null)
            return null;

        var agora = relogio.GetUtcNow();
        var lote = silo.RegistarEntrada(pedido.DataEntrada ?? agora, pedido.Toneladas, pedido.HumidadeEntrada,
            pedido.Impurezas, pedido.Origem, pedido.PrecoToneladaKz, agora);
        db.Lotes.Add(lote);
        await db.SaveChangesAsync(ct);
        filaAnalise.Pedir(siloId);
        return Resposta(silo);
    }

    public async Task<StockSiloResposta?> RegistarSaidaAsync(Guid siloId, RegistarSaidaPedido pedido, CancellationToken ct)
    {
        var silo = await CarregarAsync(siloId, comRastreio: true, ct);
        if (silo is null)
            return null;

        var agora = relogio.GetUtcNow();
        var movimentos = silo.RegistarSaida(pedido.Toneladas, pedido.Destino, pedido.DataHora is { } d && d <= agora ? d : agora);
        db.MovimentosLote.AddRange(movimentos);
        await db.SaveChangesAsync(ct);
        filaAnalise.Pedir(siloId);
        return Resposta(silo);
    }

    private Task<Silo?> CarregarAsync(Guid siloId, bool comRastreio, CancellationToken ct)
    {
        var consulta = db.Silos.Include(s => s.Lotes).ThenInclude(l => l.Movimentos).Where(s => s.Id == siloId);
        return (comRastreio ? consulta : consulta.AsNoTracking()).FirstOrDefaultAsync(ct);
    }

    private static StockSiloResposta Resposta(Silo s) =>
        new(s.Id, s.Codigo, s.CapacidadeToneladas, s.StockToneladas, s.CapacidadeLivreToneladas,
            Math.Round(s.PrecoMedioToneladaKz, 0), Math.Round(s.PrecoMedioToneladaKz * s.StockToneladas, 0),
            s.HumidadeEntradaMedia is { } h ? Math.Round(h, 1) : null, s.DataEntradaMaisAntiga,
            s.Lotes.OrderByDescending(l => l.DataEntrada).Select(l => new LoteResposta(
                    l.Id, l.DataEntrada, l.ToneladasEntrada, l.ToneladasActuais, l.HumidadeEntrada, l.Impurezas, l.Origem,
                    l.PrecoToneladaKz, l.Estado,
                    l.Movimentos.OrderByDescending(m => m.DataHora).Select(m => new MovimentoResposta(m.DataHora, m.Toneladas, m.Destino)).ToList()))
                .ToList());
}
