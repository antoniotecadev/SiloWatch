using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Application.Eventos;
using SiloWatch.Application.Notificacoes;
using SiloWatch.Domain.Analise;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Decisao;
using SiloWatch.Domain.Entidades;
using SiloWatch.Domain.Parametros;

namespace SiloWatch.Application.Analise;

/// <summary>Resumo de um silo para o painel (o detalhe por sensor fica no AnaliseSiloResposta).</summary>
public sealed record ResumoAnaliseSilo(
    Guid SiloId, string Codigo, EstadoSilo Estado, int IndiceRisco, double? DiasAteCritico,
    int SensoresAtencao, int SensoresCriticos, int SensoresAvariados, int AlertasAbertos,
    bool SemComunicacao, DateTimeOffset? CalculadoEm, DateTimeOffset? DadosAte);

public sealed record AnaliseSiloResposta(
    Guid SiloId, string Codigo, string Unidade, DateTimeOffset CalculadoEm, DateTimeOffset? DadosAte,
    bool SemComunicacao, int IndiceRisco, EstadoSilo Estado,
    int SensoresValidos, int SensoresAtencao, int SensoresCriticos, int SensoresAvariados, int SensoresSemDados,
    double? DiasAteCritico, IReadOnlyList<ResultadoSensor> Sensores,
    decimal StockToneladas = 0, decimal ToneladasRisco = 0, decimal ValorRiscoKz = 0, string? Problema = null);

/// <summary>
/// Caso de uso do motor (RF-14 a RF-17): carrega as leituras recentes de um silo, corre as regras do
/// domínio, grava o estado de cada sensor e o instantâneo do silo, gere os alertas (RN-09, RN-10)
/// e notifica (RF-21). As regras em si estão no domínio (MotorAnalise); aqui só há "ir buscar e gravar".
/// </summary>
public sealed class AnaliseService(
    IAppDbContext db,
    NotificacaoService notificacoes,
    CanalEventos eventos,
    TimeProvider relogio,
    ILogger<AnaliseService> log)
{
    /// <summary>
    /// Uma análise de cada vez em toda a aplicação: o worker e um pedido manual nunca analisam o mesmo
    /// silo em simultâneo, o que podia criar alertas repetidos (RN-10).
    /// </summary>
    private static readonly SemaphoreSlim Exclusivo = new(1, 1);

    public static readonly JsonSerializerOptions OpcoesJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Analisa um silo agora. Devolve null se o silo não existe.</summary>
    public async Task<AnaliseSiloResposta?> AnalisarSiloAsync(Guid siloId, CancellationToken ct)
    {
        await Exclusivo.WaitAsync(ct);
        try
        {
            return await AnalisarAsync(siloId, ct);
        }
        finally
        {
            Exclusivo.Release();
        }
    }

    /// <summary>O último resultado gravado; se o silo nunca foi analisado, analisa agora.</summary>
    public async Task<AnaliseSiloResposta?> ObterAnaliseAsync(Guid siloId, CancellationToken ct)
    {
        var dados = await (
                from a in db.AnalisesSilo.AsNoTracking()
                join s in db.Silos on a.SiloId equals s.Id
                join u in db.Unidades on s.UnidadeId equals u.Id
                where a.SiloId == siloId
                select new { Analise = a, s.Codigo, Unidade = u.Nome })
            .FirstOrDefaultAsync(ct);

        if (dados is null)
            return await AnalisarSiloAsync(siloId, ct);

        var sensores = JsonSerializer.Deserialize<List<ResultadoSensor>>(dados.Analise.SensoresJson, OpcoesJson) ?? [];
        return Resposta(dados.Analise, dados.Codigo, dados.Unidade, sensores);
    }

    /// <summary>Estado de todos os silos de uma unidade (base do painel da semana 4). null = unidade não existe.</summary>
    public async Task<IReadOnlyList<ResumoAnaliseSilo>?> ResumoUnidadeAsync(Guid unidadeId, CancellationToken ct)
    {
        if (!await db.Unidades.AnyAsync(u => u.Id == unidadeId, ct))
            return null;

        var linhas = await (
                from s in db.Silos.AsNoTracking()
                where s.UnidadeId == unidadeId
                join a in db.AnalisesSilo on s.Id equals a.SiloId into analises
                from a in analises.DefaultIfEmpty()
                orderby s.Codigo
                select new
                {
                    s.Id, s.Codigo, Analise = a,
                    Abertos = db.Alertas.Count(al => al.SiloId == s.Id && al.Estado != EstadoAlerta.Resolvido)
                })
            .ToListAsync(ct);

        return linhas.Select(l => l.Analise is null
                ? new ResumoAnaliseSilo(l.Id, l.Codigo, EstadoSilo.SemDados, 0, null, 0, 0, 0, l.Abertos, false, null, null)
                : new ResumoAnaliseSilo(l.Id, l.Codigo, l.Analise.Estado, l.Analise.IndiceRisco, l.Analise.DiasAteCritico,
                    l.Analise.SensoresAtencao, l.Analise.SensoresCriticos, l.Analise.SensoresAvariados, l.Abertos,
                    l.Analise.SemComunicacao, l.Analise.CalculadoEm, l.Analise.DadosAte))
            .ToList();
    }

    public Task<List<Guid>> IdsDosSilosAsync(CancellationToken ct) => db.Silos.Select(s => s.Id).ToListAsync(ct);

    // ---------- A análise ----------

    private async Task<AnaliseSiloResposta?> AnalisarAsync(Guid siloId, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var silo = await db.Silos
            .Include(s => s.TipoGrao)
            .Include(s => s.Parametros)
            .Include(s => s.Unidade)
            .Include(s => s.Cabos).ThenInclude(c => c.Sensores)
            .FirstOrDefaultAsync(s => s.Id == siloId, ct);
        if (silo is null)
            return null;

        var parametros = ParametrosDoSilo(silo);
        var sensores = silo.Cabos.SelectMany(c => c.Sensores.Select(s => (Cabo: c.Numero, Sensor: s))).ToList();

        // Período de leituras a carregar: as horas de que as regras precisam, a contar da leitura mais recente.
        var maisRecente = sensores.Max(x => x.Sensor.UltimaLeituraEm) ?? agora;
        var desde = maisRecente.AddHours(-MotorAnalise.HorasDeHistoricoNecessarias(parametros) - 1);

        var leituras = await (
                from l in db.Leituras.AsNoTracking()
                join s in db.Sensores on l.SensorId equals s.Id
                join c in db.Cabos on s.CaboId equals c.Id
                where c.SiloId == siloId && l.DataHora >= desde && l.Qualidade != QualidadeLeitura.Ma
                select new { l.SensorId, l.DataHora, l.Valor })
            .ToListAsync(ct);
        var porSensor = leituras.ToLookup(l => l.SensorId, l => new PontoSerie(l.DataHora, l.Valor));

        var entrada = sensores
            .Select(x => new SensorParaAnalise(x.Sensor.Id, x.Sensor.Endereco, x.Cabo, x.Sensor.Nivel,
                porSensor[x.Sensor.Id].ToList(), x.Sensor.UltimaLeituraEm is not null))
            .ToList();

        var resultado = MotorAnalise.AnalisarSilo(silo.Id, silo.Codigo, parametros, entrada, agora);

        // Estado de cada sensor (o mapa de calor da semana 4 lê daqui).
        var estados = resultado.Sensores.ToDictionary(r => r.SensorId, r => r.Estado);
        foreach (var (_, sensor) in sensores)
            sensor.DefinirEstado(estados[sensor.Id]);

        // Instantâneo do silo: uma linha por silo, actualizada.
        var analise = await db.AnalisesSilo.FirstOrDefaultAsync(a => a.SiloId == silo.Id, ct);
        if (analise is null)
        {
            analise = new AnaliseSilo(silo.Id);
            db.AnalisesSilo.Add(analise);
        }
        analise.Actualizar(resultado, JsonSerializer.Serialize(resultado.Sensores, OpcoesJson));

        // RN-07: toneladas e kwanzas em risco, a partir dos lotes activos (preço médio pesado pelas toneladas).
        var lotes = await db.Lotes.AsNoTracking()
            .Where(l => l.SiloId == silo.Id && l.Estado == EstadoLote.Activo && l.ToneladasActuais > 0)
            .Select(l => new { l.ToneladasActuais, l.PrecoToneladaKz })
            .ToListAsync(ct);
        var stock = lotes.Sum(l => l.ToneladasActuais);
        var precoMedio = stock == 0 ? 0 : lotes.Sum(l => l.ToneladasActuais * l.PrecoToneladaKz) / stock;
        var (toneladasRisco, valorRisco) = Risco.EmRisco(stock, resultado.SensoresValidos,
            resultado.SensoresAtencao + resultado.SensoresCriticos, precoMedio);
        analise.DefinirRisco(stock, toneladasRisco, valorRisco, Math.Round(precoMedio, 0), Risco.ProblemaPrincipal(resultado.Sensores));

        // Alertas (RN-09, RN-10).
        var abertos = await db.Alertas
            .Where(a => a.SiloId == silo.Id && a.Estado != EstadoAlerta.Resolvido)
            .ToListAsync(ct);
        var novos = GestorAlertas.Reconciliar(resultado, abertos, agora);
        db.Alertas.AddRange(novos);
        await db.SaveChangesAsync(ct);

        foreach (var alerta in novos)
            log.LogInformation("Alerta novo: {Severidade} {Regra} no {Sensor} (silo {Silo}). {Mensagem}",
                alerta.Severidade, alerta.Regra, alerta.Sensor, silo.Codigo, alerta.Mensagem);

        // Notificações (RF-21): alertas novos e alertas que subiram de severidade.
        var porNotificar = abertos.Concat(novos).Where(a => a.PrecisaNotificacao).ToList();
        if (porNotificar.Count > 0)
        {
            var contexto = new ContextoAlerta(silo.UnidadeId, silo.Codigo, silo.Unidade?.Nome ?? string.Empty, toneladasRisco, valorRisco);
            foreach (var alerta in porNotificar)
                await notificacoes.NotificarAsync(alerta, contexto, ct);
            await db.SaveChangesAsync(ct);
        }

        // Tempo real (RNF-11): os ecrãs abertos actualizam-se.
        foreach (var alerta in porNotificar)
            eventos.Publicar(new EventoSiloWatch("alerta", silo.UnidadeId, silo.Id, alerta.Id, alerta.Severidade.ToString(), agora));
        eventos.Publicar(new EventoSiloWatch("analise", silo.UnidadeId, silo.Id, null, resultado.Estado.ToString(), agora));

        return Resposta(analise, silo.Codigo, silo.Unidade?.Nome ?? string.Empty, resultado.Sensores);
    }

    /// <summary>
    /// Parâmetros do tipo de grão com as sobreposições do silo (RF-05). Se as sobreposições tiverem ficado
    /// incoerentes (ex.: depois de remover só uma delas), usa os do tipo de grão e avisa no log.
    /// </summary>
    private ParametrosAnalise ParametrosDoSilo(Silo silo)
    {
        var doTipoGrao = silo.TipoGrao?.Parametros ?? new ParametrosAnalise();
        try
        {
            return silo.ParametrosEfectivos(doTipoGrao);
        }
        catch (DomainException ex)
        {
            log.LogWarning("Parâmetros do silo {Silo} incoerentes ({Erro}). A usar os do tipo de grão.", silo.Codigo, ex.Message);
            return doTipoGrao;
        }
    }

    private static AnaliseSiloResposta Resposta(AnaliseSilo a, string codigo, string unidade, IReadOnlyList<ResultadoSensor> sensores) =>
        new(a.SiloId, codigo, unidade, a.CalculadoEm, a.DadosAte, a.SemComunicacao, a.IndiceRisco, a.Estado,
            a.SensoresValidos, a.SensoresAtencao, a.SensoresCriticos, a.SensoresAvariados, a.SensoresSemDados,
            a.DiasAteCritico, sensores.OrderBy(s => s.Cabo).ThenBy(s => s.Nivel).ToList(),
            a.StockToneladas, a.ToneladasRisco, a.ValorRiscoKz, a.Problema);
}
