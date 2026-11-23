using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Leituras;

public sealed record PontoLeitura(DateTimeOffset DataHora, double Valor, QualidadeLeitura Qualidade);

/// <summary>
/// Série de um sensor. MaiorIntervaloSemLeituras serve para confirmar a HU-10: depois de cortar a
/// internet e voltar a ligar, não deve haver nenhum intervalo muito maior do que o de recolha.
/// </summary>
public sealed record SerieSensorResposta(
    Guid SensorId,
    string Sensor,
    DateTimeOffset Desde,
    DateTimeOffset Ate,
    int Total,
    TimeSpan? MaiorIntervaloSemLeituras,
    IReadOnlyList<PontoLeitura> Leituras);

/// <summary>Último valor de cada sensor de um silo: a base do mapa de calor da semana 4.</summary>
public sealed record LeituraActualResposta(
    Guid SensorId,
    string Sensor,
    int Cabo,
    int Nivel,
    DateTimeOffset? UltimaLeituraEm,
    double? Valor);

/// <summary>Consultas às leituras gravadas. Só leitura: nada aqui altera a base de dados.</summary>
public sealed class LeiturasService(IAppDbContext db, TimeProvider relogio)
{
    public static readonly TimeSpan PeriodoMaximo = TimeSpan.FromDays(31);

    public async Task<SerieSensorResposta?> SerieDoSensorAsync(Guid sensorId, DateTimeOffset? desde, DateTimeOffset? ate, CancellationToken ct)
    {
        var sensor = await db.Sensores.AsNoTracking()
            .Where(s => s.Id == sensorId)
            .Select(s => new { s.Id, s.Endereco })
            .FirstOrDefaultAsync(ct);
        if (sensor is null)
            return null;

        var fim = ate ?? relogio.GetUtcNow();
        var inicio = desde ?? fim.AddHours(-24);
        if (inicio >= fim)
            throw new DomainException("'desde' tem de ser anterior a 'ate'.");
        if (fim - inicio > PeriodoMaximo)
            throw new DomainException($"O período máximo é de {PeriodoMaximo.TotalDays} dias.");

        var pontos = await db.Leituras.AsNoTracking()
            .Where(l => l.SensorId == sensorId && l.DataHora >= inicio && l.DataHora <= fim)
            .OrderBy(l => l.DataHora)
            .Select(l => new PontoLeitura(l.DataHora, l.Valor, l.Qualidade))
            .ToListAsync(ct);

        TimeSpan? maiorIntervalo = null;
        for (var i = 1; i < pontos.Count; i++)
        {
            var intervalo = pontos[i].DataHora - pontos[i - 1].DataHora;
            if (maiorIntervalo is null || intervalo > maiorIntervalo)
                maiorIntervalo = intervalo;
        }

        return new SerieSensorResposta(sensor.Id, sensor.Endereco, inicio, fim, pontos.Count, maiorIntervalo, pontos);
    }

    public async Task<IReadOnlyList<LeituraActualResposta>?> ActuaisDoSiloAsync(Guid siloId, CancellationToken ct)
    {
        if (!await db.Silos.AnyAsync(s => s.Id == siloId, ct))
            return null;

        // Para cada sensor, a leitura mais recente. O SQL Server resolve isto com um "TOP 1" por sensor
        // usando a chave primária (SensorId, DataHora), por isso é rápido mesmo com milhões de linhas.
        return await (
                from s in db.Sensores
                join c in db.Cabos on s.CaboId equals c.Id
                where c.SiloId == siloId
                orderby c.Numero, s.Nivel
                select new LeituraActualResposta(
                    s.Id, s.Endereco, c.Numero, s.Nivel, s.UltimaLeituraEm,
                    db.Leituras
                        .Where(l => l.SensorId == s.Id)
                        .OrderByDescending(l => l.DataHora)
                        .Select(l => (double?)l.Valor)
                        .FirstOrDefault()))
            .AsNoTracking()
            .ToListAsync(ct);
    }
}
