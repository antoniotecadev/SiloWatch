using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Application.Analise;
using SiloWatch.Application.Comum;
using SiloWatch.Contracts;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Ingestao;

/// <summary>
/// RF-09: recebe lotes de leituras do gateway, valida-os e grava-os sem duplicar (RNF-07).
///
/// Como funciona a idempotência: a chave primária da tabela Leituras é (SensorId, DataHora).
/// Antes de gravar, procuramos que pares já existem e saltamo-los. Assim, se o gateway reenviar um
/// lote (porque a resposta se perdeu na rede), nada é gravado duas vezes e a resposta diz "Duplicadas".
/// </summary>
public sealed class IngestaoService(IAppDbContext db, TimeProvider relogio, FilaAnalise filaAnalise)
{
    /// <summary>Relógios do gateway e do servidor nunca estão perfeitamente acertados; toleramos esta diferença.</summary>
    public static readonly TimeSpan ToleranciaFuturo = TimeSpan.FromMinutes(5);

    public async Task<ResultadoIngestao> ReceberAsync(Guid gatewayId, LoteLeituras lote, CancellationToken ct)
    {
        var leituras = lote.Leituras ?? [];
        if (leituras.Count > ApiGateway.MaximoLeiturasPorLote)
            throw new DomainException($"Um lote não pode ter mais de {ApiGateway.MaximoLeiturasPorLote} leituras.");

        var agora = relogio.GetUtcNow();
        var gateway = await db.Gateways.FirstOrDefaultAsync(g => g.Id == gatewayId, ct)
            ?? throw new DomainException("Gateway desconhecido.");

        // Cada contacto conta como sinal de vida, mesmo um lote vazio (RF-11).
        gateway.RegistarContacto(agora, lote.LeiturasPendentes);

        if (leituras.Count == 0)
        {
            await db.SaveChangesAsync(ct);
            return new ResultadoIngestao(0, 0, 0, []);
        }

        // 1. Sensores que este gateway pode escrever: os da sua unidade (um gateway nunca escreve noutra fábrica).
        var idsPedidos = leituras.Select(l => l.SensorId).Distinct().ToList();
        var autorizados = await (
                from s in db.Sensores
                join c in db.Cabos on s.CaboId equals c.Id
                join si in db.Silos on c.SiloId equals si.Id
                where si.UnidadeId == gateway.UnidadeId && idsPedidos.Contains(s.Id)
                select new { Sensor = s, c.SiloId })
            .ToListAsync(ct);
        var sensores = autorizados.ToDictionary(x => x.Sensor.Id, x => x.Sensor);
        var siloDoSensor = autorizados.ToDictionary(x => x.Sensor.Id, x => x.SiloId);

        // 2. Validar cada leitura e tirar duplicados dentro do próprio lote.
        var rejeitadas = new List<LeituraRejeitada>();
        var candidatas = new Dictionary<(Guid, DateTimeOffset), Leitura>();
        var duplicadas = 0;

        for (var i = 0; i < leituras.Count; i++)
        {
            var l = leituras[i];
            if (!sensores.ContainsKey(l.SensorId))
            {
                rejeitadas.Add(new LeituraRejeitada(i, l.SensorId, "Sensor desconhecido ou de outra unidade."));
                continue;
            }
            if (l.DataHora > agora + ToleranciaFuturo)
            {
                rejeitadas.Add(new LeituraRejeitada(i, l.SensorId, "Data/hora no futuro. Verifique o relógio do gateway."));
                continue;
            }
            if (!double.IsFinite(l.Valor))
            {
                rejeitadas.Add(new LeituraRejeitada(i, l.SensorId, "Valor não numérico."));
                continue;
            }

            var leitura = new Leitura(l.SensorId, l.DataHora, l.Valor, l.Qualidade.ParaDominio());
            if (!candidatas.TryAdd((leitura.SensorId, leitura.DataHora), leitura))
                duplicadas++;
        }

        // 3. Saltar as que já estão na base de dados (lote reenviado).
        if (candidatas.Count > 0)
        {
            var ids = candidatas.Keys.Select(k => k.Item1).Distinct().ToList();
            var desde = candidatas.Keys.Min(k => k.Item2);
            var ate = candidatas.Keys.Max(k => k.Item2);

            var existentes = await db.Leituras.AsNoTracking()
                .Where(l => ids.Contains(l.SensorId) && l.DataHora >= desde && l.DataHora <= ate)
                .Select(l => new { l.SensorId, l.DataHora })
                .ToListAsync(ct);

            foreach (var e in existentes)
                if (candidatas.Remove((e.SensorId, e.DataHora)))
                    duplicadas++;
        }

        // 4. Gravar as novas e actualizar a hora da última leitura de cada sensor.
        db.Leituras.AddRange(candidatas.Values);
        foreach (var porSensor in candidatas.Values.GroupBy(l => l.SensorId))
            sensores[porSensor.Key].RegistarLeitura(porSensor.Max(l => l.DataHora));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Raro: dois pedidos com as mesmas leituras ao mesmo tempo. Nada fica gravado deste pedido;
            // o gateway volta a tentar e, nessa altura, as leituras contam como duplicadas.
            throw new ConflitoException("O lote chocou com outro envio em curso. Tente novamente.");
        }

        // 5. RF-14: pedir a análise dos silos que receberam leituras novas (corre em segundo plano).
        filaAnalise.Pedir(candidatas.Values.Select(l => siloDoSensor[l.SensorId]).Distinct());

        return new ResultadoIngestao(leituras.Count, candidatas.Count, duplicadas, rejeitadas);
    }
}
