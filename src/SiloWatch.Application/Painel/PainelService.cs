using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Application.Acesso;
using SiloWatch.Application.Analise;
using SiloWatch.Domain.Analise;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;
using SiloWatch.Domain.Parametros;

namespace SiloWatch.Application.Painel;

// ---------- Visão geral (RF-28, HU-01) ----------

public sealed record PainelResposta(DateTimeOffset GeradoEm, int AlertasAbertos, int AlertasCriticos, IReadOnlyList<PainelUnidade> Unidades,
    decimal ToneladasRisco = 0, decimal ValorRiscoKz = 0);

public sealed record PainelUnidade(
    Guid Id, string Nome, string Localidade, string Cliente, EstadoSilo PiorEstado, int AlertasAbertos,
    IReadOnlyList<PainelGateway> Gateways, IReadOnlyList<PainelSilo> Silos,
    decimal StockToneladas = 0, decimal ToneladasRisco = 0, decimal ValorRiscoKz = 0);

public sealed record PainelGateway(Guid Id, string Nome, EstadoLigacao Estado, DateTimeOffset? UltimoContactoEm, int LeiturasPendentes);

public sealed record PainelSilo(
    Guid Id, string Codigo, string TipoGrao, decimal CapacidadeToneladas, EstadoSilo Estado, int IndiceRisco,
    double? DiasAteCritico, int TotalSensores, int SensoresAtencao, int SensoresCriticos, int SensoresAvariados,
    int AlertasAbertos, int AlertasCriticos, bool SemComunicacao, DateTimeOffset? DadosAte, DateTimeOffset? CalculadoEm,
    decimal StockToneladas = 0, decimal ToneladasRisco = 0, decimal ValorRiscoKz = 0, string? Problema = null);

// ---------- Mapa de calor (RF-29, HU-03) ----------

public sealed record LimitesSilo(
    double TemperaturaAtencao, double TemperaturaCritica, double VelocidadeAtencao, double VelocidadeCritica,
    double FaixaMinima, double FaixaMaxima, double JanelaAnaliseHoras)
{
    public static LimitesSilo De(ParametrosAnalise p) =>
        new(p.TemperaturaAtencao, p.TemperaturaCritica, p.VelocidadeAtencao, p.VelocidadeCritica,
            p.FaixaMinima, p.FaixaMaxima, p.JanelaAnaliseHoras);
}

public sealed record SensorMapa(
    Guid Id, string Endereco, int Nivel, double AlturaMetros, EstadoSensor Estado, double? Temperatura,
    double? VelocidadeGrausDia, double? DiasAteCritico, DateTimeOffset? UltimaLeituraEm, string? Motivo);

public sealed record CaboMapa(int Numero, double PosicaoX, double PosicaoY, IReadOnlyList<SensorMapa> Sensores);

public sealed record MapaSiloResposta(
    Guid SiloId, string Codigo, Guid UnidadeId, string Unidade, string TipoGrao, double AlturaMetros,
    int NumeroCabos, int NumeroNiveis, LimitesSilo Limites, EstadoSilo Estado, int IndiceRisco, double? DiasAteCritico,
    bool SemComunicacao, DateTimeOffset? CalculadoEm, DateTimeOffset? DadosAte, IReadOnlyList<CaboMapa> Cabos,
    decimal CapacidadeToneladas = 0, decimal StockToneladas = 0, decimal ToneladasRisco = 0, decimal ValorRiscoKz = 0, string? Problema = null);

// ---------- Gráfico de um sensor (RF-30) ----------

public sealed record PontoHora(DateTimeOffset Hora, double Media, double Minimo, double Maximo, int Leituras);

public sealed record PontoPrevisao(DateTimeOffset DataHora, double Temperatura);

public sealed record GraficoSensorResposta(
    Guid SensorId, string Endereco, Guid SiloId, string Silo, int Cabo, int Nivel, double AlturaMetros,
    LimitesSilo Limites, EstadoSensor Estado, double? Temperatura, double? VelocidadeGrausDia, double? DiasAteCritico,
    DateTimeOffset? CriticoPrevistoEm, string? Motivo, DateTimeOffset Desde, DateTimeOffset Ate,
    IReadOnlyList<PontoHora> Historico, IReadOnlyList<PontoPrevisao> Previsao);

/// <summary>
/// Dados para o dashboard (semana 4). Só leitura. A visão geral só mostra as unidades a que o utilizador
/// tem acesso; o mapa e o gráfico são protegidos na API (403) antes de chegarem aqui.
/// </summary>
public sealed class PainelService(IAppDbContext db, AnaliseService analise, ControloAcesso acesso, TimeProvider relogio)
{
    public const int HorasMaximasGrafico = 24 * 31;

    /// <summary>Até onde se desenha a previsão: no máximo 7 dias, ou até 1 dia depois do crítico previsto.</summary>
    public static readonly TimeSpan HorizontePrevisaoMaximo = TimeSpan.FromDays(7);

    public async Task<PainelResposta> VisaoGeralAsync(CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var unidadesQuery = from u in db.Unidades.AsNoTracking()
                            join c in db.Clientes on u.ClienteId equals c.Id
                            select new { u.Id, u.Nome, u.Localidade, Cliente = c.Nome };
        if (await acesso.UnidadesPermitidasAsync(ct) is { } permitidas)
        {
            var lista = permitidas.ToList();
            unidadesQuery = unidadesQuery.Where(u => lista.Contains(u.Id));
        }
        var unidades = await unidadesQuery.OrderBy(u => u.Cliente).ThenBy(u => u.Nome).ToListAsync(ct);
        var ids = unidades.Select(u => u.Id).ToList();

        var silos = await (
                from s in db.Silos.AsNoTracking()
                where ids.Contains(s.UnidadeId)
                join t in db.TiposGrao on s.TipoGraoId equals t.Id
                join a in db.AnalisesSilo on s.Id equals a.SiloId into analises
                from a in analises.DefaultIfEmpty()
                select new
                {
                    s.Id, s.UnidadeId, s.Codigo, s.CapacidadeToneladas, TipoGrao = t.Nome, Analise = a,
                    TotalSensores = s.Cabos.SelectMany(c => c.Sensores).Count()
                })
            .ToListAsync(ct);

        var alertas = await (
                from al in db.Alertas.AsNoTracking()
                join s in db.Silos on al.SiloId equals s.Id
                where al.Estado != EstadoAlerta.Resolvido && ids.Contains(s.UnidadeId)
                group al by new { al.SiloId, al.Severidade } into g
                select new { g.Key.SiloId, g.Key.Severidade, Total = g.Count() })
            .ToListAsync(ct);

        var gateways = await db.Gateways.AsNoTracking().Where(g => ids.Contains(g.UnidadeId)).ToListAsync(ct);

        int Abertos(Guid siloId) => alertas.Where(a => a.SiloId == siloId).Sum(a => a.Total);
        int Criticos(Guid siloId) => alertas.Where(a => a.SiloId == siloId && a.Severidade == SeveridadeAlerta.Critico).Sum(a => a.Total);

        var resultado = unidades.Select(u =>
        {
            var silosDaUnidade = silos.Where(s => s.UnidadeId == u.Id).OrderBy(s => s.Codigo).Select(s => s.Analise is null
                    ? new PainelSilo(s.Id, s.Codigo, s.TipoGrao, s.CapacidadeToneladas, EstadoSilo.SemDados, 0, null,
                        s.TotalSensores, 0, 0, 0, Abertos(s.Id), Criticos(s.Id), false, null, null)
                    : new PainelSilo(s.Id, s.Codigo, s.TipoGrao, s.CapacidadeToneladas, s.Analise.Estado, s.Analise.IndiceRisco,
                        s.Analise.DiasAteCritico, s.TotalSensores, s.Analise.SensoresAtencao, s.Analise.SensoresCriticos,
                        s.Analise.SensoresAvariados, Abertos(s.Id), Criticos(s.Id), s.Analise.SemComunicacao,
                        s.Analise.DadosAte, s.Analise.CalculadoEm,
                        s.Analise.StockToneladas, s.Analise.ToneladasRisco, s.Analise.ValorRiscoKz, s.Analise.Problema))
                .ToList();

            return new PainelUnidade(
                u.Id, u.Nome, u.Localidade, u.Cliente,
                silosDaUnidade.Select(s => s.Estado).DefaultIfEmpty(EstadoSilo.SemDados).Max(),
                silosDaUnidade.Sum(s => s.AlertasAbertos),
                gateways.Where(g => g.UnidadeId == u.Id).OrderBy(g => g.Nome)
                    .Select(g => new PainelGateway(g.Id, g.Nome, g.EstadoEm(agora), g.UltimoContactoEm, g.LeiturasPendentes))
                    .ToList(),
                silosDaUnidade,
                // HU-01: o total em risco da unidade é a soma dos silos.
                silosDaUnidade.Sum(s => s.StockToneladas), silosDaUnidade.Sum(s => s.ToneladasRisco), silosDaUnidade.Sum(s => s.ValorRiscoKz));
        }).ToList();

        return new PainelResposta(agora, alertas.Sum(a => a.Total),
            alertas.Where(a => a.Severidade == SeveridadeAlerta.Critico).Sum(a => a.Total), resultado,
            resultado.Sum(u => u.ToneladasRisco), resultado.Sum(u => u.ValorRiscoKz));
    }

    public async Task<MapaSiloResposta?> MapaAsync(Guid siloId, CancellationToken ct)
    {
        var silo = await db.Silos.AsNoTracking()
            .Include(s => s.Unidade)
            .Include(s => s.TipoGrao)
            .Include(s => s.Parametros)
            .Include(s => s.Cabos).ThenInclude(c => c.Sensores)
            .FirstOrDefaultAsync(s => s.Id == siloId, ct);
        if (silo is null)
            return null;

        var resultado = await analise.ObterAnaliseAsync(siloId, ct);
        var porSensor = resultado?.Sensores.ToDictionary(s => s.SensorId) ?? [];

        var cabos = silo.Cabos.OrderBy(c => c.Numero).Select(c => new CaboMapa(c.Numero, c.PosicaoX, c.PosicaoY,
                c.Sensores.OrderBy(s => s.Nivel).Select(s =>
                {
                    porSensor.TryGetValue(s.Id, out var r);
                    return new SensorMapa(s.Id, s.Endereco, s.Nivel, s.AlturaMetros, r?.Estado ?? s.Estado,
                        r?.Temperatura, r?.VelocidadeGrausDia, r?.DiasAteCritico, r?.UltimaLeituraEm ?? s.UltimaLeituraEm,
                        r?.Ocorrencias.FirstOrDefault()?.Explicacao);
                }).ToList()))
            .ToList();

        return new MapaSiloResposta(
            silo.Id, silo.Codigo, silo.UnidadeId, silo.Unidade?.Nome ?? string.Empty, silo.TipoGrao?.Nome ?? string.Empty,
            silo.AlturaMetros, cabos.Count, cabos.Select(c => c.Sensores.Count).DefaultIfEmpty(0).Max(),
            LimitesSilo.De(Parametros(silo)),
            resultado?.Estado ?? EstadoSilo.SemDados, resultado?.IndiceRisco ?? 0, resultado?.DiasAteCritico,
            resultado?.SemComunicacao ?? false, resultado?.CalculadoEm, resultado?.DadosAte, cabos,
            silo.CapacidadeToneladas, resultado?.StockToneladas ?? 0, resultado?.ToneladasRisco ?? 0, resultado?.ValorRiscoKz ?? 0, resultado?.Problema);
    }

    public async Task<GraficoSensorResposta?> GraficoAsync(Guid sensorId, int? horas, CancellationToken ct)
    {
        var info = await (
                from s in db.Sensores.AsNoTracking()
                join c in db.Cabos on s.CaboId equals c.Id
                where s.Id == sensorId
                select new { Sensor = s, Cabo = c.Numero, c.SiloId })
            .FirstOrDefaultAsync(ct);
        if (info is null)
            return null;

        var silo = await db.Silos.AsNoTracking()
            .Include(s => s.TipoGrao)
            .Include(s => s.Parametros)
            .FirstAsync(s => s.Id == info.SiloId, ct);
        var parametros = Parametros(silo);

        var agora = relogio.GetUtcNow();
        var periodo = TimeSpan.FromHours(Math.Clamp(horas ?? 72, 1, HorasMaximasGrafico));
        var desde = agora - periodo;

        // RNF-09: o gráfico usa agregados horários (média, mínimo e máximo de cada hora).
        var leituras = await db.Leituras.AsNoTracking()
            .Where(l => l.SensorId == sensorId && l.DataHora >= desde && l.Qualidade != QualidadeLeitura.Ma)
            .Select(l => new { l.DataHora, l.Valor })
            .ToListAsync(ct);
        var historico = leituras
            .GroupBy(l => new DateTimeOffset(l.DataHora.UtcTicks - l.DataHora.UtcTicks % TimeSpan.TicksPerHour, TimeSpan.Zero))
            .OrderBy(g => g.Key)
            .Select(g => new PontoHora(g.Key, Math.Round(g.Average(l => l.Valor), 2), g.Min(l => l.Valor), g.Max(l => l.Valor), g.Count()))
            .ToList();

        // Valores do motor (estado, velocidade, dias até ao crítico) a partir da última análise do silo.
        var analiseSilo = await db.AnalisesSilo.AsNoTracking().FirstOrDefaultAsync(a => a.SiloId == info.SiloId, ct);
        var resultado = analiseSilo is null
            ? null
            : JsonSerializer.Deserialize<List<ResultadoSensor>>(analiseSilo.SensoresJson, AnaliseService.OpcoesJson)?
                .FirstOrDefault(r => r.SensorId == sensorId);

        // Previsão: prolonga a recta da regressão (velocidade) a partir da temperatura actual.
        var previsao = new List<PontoPrevisao>();
        DateTimeOffset? criticoEm = null;
        if (resultado is { Temperatura: { } t, VelocidadeGrausDia: { } v, UltimaLeituraEm: { } inicio } && v > 0)
        {
            if (resultado.DiasAteCritico is { } d)
                criticoEm = inicio.AddDays(d);
            var horizonte = TimeSpan.FromDays(Math.Min(HorizontePrevisaoMaximo.TotalDays, Math.Max(1, (resultado.DiasAteCritico ?? 6) + 1)));
            for (var passo = TimeSpan.Zero; passo <= horizonte; passo += TimeSpan.FromHours(3))
                previsao.Add(new PontoPrevisao(inicio + passo, Math.Round(t + v * passo.TotalDays, 2)));
        }

        return new GraficoSensorResposta(
            sensorId, info.Sensor.Endereco, silo.Id, silo.Codigo, info.Cabo, info.Sensor.Nivel, info.Sensor.AlturaMetros,
            LimitesSilo.De(parametros), resultado?.Estado ?? info.Sensor.Estado, resultado?.Temperatura,
            resultado?.VelocidadeGrausDia, resultado?.DiasAteCritico, criticoEm, resultado?.Ocorrencias.FirstOrDefault()?.Explicacao,
            desde, agora, historico, previsao);
    }

    private static ParametrosAnalise Parametros(Silo silo)
    {
        var doTipoGrao = silo.TipoGrao?.Parametros ?? new ParametrosAnalise();
        try
        {
            return silo.ParametrosEfectivos(doTipoGrao);
        }
        catch (DomainException)
        {
            return doTipoGrao;
        }
    }
}
