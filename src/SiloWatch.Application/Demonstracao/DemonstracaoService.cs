using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Application.Alertas;
using SiloWatch.Application.Analise;
using SiloWatch.Connectors.Simulador;
using SiloWatch.Domain.Analise;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Demonstracao;

public enum TipoCenarioDemo { PontoQuente, SensorAvariado, MigracaoHumidade }

/// <summary>
/// Pedido para encenar um problema num silo. Todos os campos têm omissão:
/// PontoQuente no cabo 2 a meio da altura, a 0,8 °C/dia, iniciado há 6 dias (crítico previsto em ~4 dias).
/// </summary>
public sealed record CenarioDemoPedido(
    TipoCenarioDemo Tipo = TipoCenarioDemo.PontoQuente,
    string? Endereco = null,
    double? DiasDesdeInicio = null,
    double? VelocidadeGrausDia = null,
    TipoAvaria? Avaria = null);

public sealed record CenarioDemoResposta(
    string Silo, string Cenario, string? Endereco, DateTimeOffset Inicio, int LeiturasGeradas,
    AnaliseSiloResposta? Analise, IReadOnlyList<AlertaResposta> AlertasAbertos, string Nota);

/// <summary>
/// Ferramentas para a demonstração (guião da secção 10): "o problema nasce" em segundos e não em dias.
///
/// Como funciona: o simulador é determinístico (mesma configuração + mesmo instante = mesmo valor).
/// 1. Põe o cenário na configuração do conector Simulador, com início no passado (ex.: há 6 dias).
/// 2. Gera, com essa configuração, o histórico que o gateway teria recolhido (de 10 em 10 min) e
///    substitui as leituras desse período.
/// 3. Analisa o silo: o alerta e o email aparecem logo.
/// O gateway recebe a nova configuração no próximo pedido (30 s em desenvolvimento) e continua a série
/// sem saltos, porque calcula exactamente os mesmos valores.
/// </summary>
public sealed class DemonstracaoService(
    IAppDbContext db,
    IGravadorLeituras gravador,
    AnaliseService analise,
    AlertasService alertas,
    TimeProvider relogio,
    ILogger<DemonstracaoService> log)
{
    public static readonly TimeSpan IntervaloHistorico = TimeSpan.FromMinutes(10);

    /// <summary>Nome com que a reposição da demonstração resolve os alertas (o relatório agrupa-os por isto).</summary>
    public const string NomeUtilizador = "Demonstração";

    /// <summary>Horas de histórico que se regeneram: as que o motor usa (72 h) mais um dia para os gráficos.</summary>
    public const double HorasHistorico = 96;

    public async Task<CenarioDemoResposta?> ActivarCenarioAsync(Guid siloId, CenarioDemoPedido pedido, CancellationToken ct)
    {
        var alvo = await CarregarAsync(siloId, ct);
        if (alvo is null)
            return null;

        var agora = relogio.GetUtcNow();
        var dias = pedido.DiasDesdeInicio ?? pedido.Tipo switch
        {
            TipoCenarioDemo.PontoQuente => 6,
            TipoCenarioDemo.SensorAvariado => 2.5,
            _ => 4
        };
        if (dias is < 0 or > 30)
            throw new DomainException("diasDesdeInicio tem de estar entre 0 e 30.");
        var velocidade = pedido.VelocidadeGrausDia ?? (pedido.Tipo == TipoCenarioDemo.MigracaoHumidade ? 0.3 : 0.8);
        if (velocidade is <= 0 or > 10)
            throw new DomainException("velocidadeGrausDia tem de estar entre 0 e 10.");

        var inicio = agora.AddDays(-dias);
        string? endereco = null;
        var cenario = new JsonObject { ["tipo"] = pedido.Tipo.ToString(), ["inicio"] = inicio.ToString("O") };

        if (pedido.Tipo == TipoCenarioDemo.MigracaoHumidade)
        {
            cenario["velocidadeGrausDia"] = velocidade;
            cenario["silo"] = alvo.Silo.Codigo;
        }
        else
        {
            endereco = EnderecoAlvo(alvo, pedido.Endereco);
            cenario["endereco"] = endereco;
            if (pedido.Tipo == TipoCenarioDemo.PontoQuente)
                cenario["velocidadeGrausDia"] = velocidade;
            else
                cenario["avaria"] = (pedido.Avaria ?? TipoAvaria.SemSinal).ToString();
        }

        var cenarios = CenariosDeOutrosSilos(alvo);
        cenarios.Add(cenario);
        GuardarCenarios(alvo, cenarios);

        var geradas = await GerarHistoricoAsync(alvo, agora, ct);
        log.LogInformation("Demonstração: cenário {Cenario} no silo {Silo} ({Endereco}), iniciado em {Inicio}. {Leituras} leituras geradas.",
            pedido.Tipo, alvo.Silo.Codigo, endereco ?? "camada de topo", inicio, geradas);

        return await RespostaAsync(alvo, pedido.Tipo.ToString(), endereco, inicio, geradas, ct);
    }

    /// <summary>Tira os cenários do silo, regenera o histórico saudável e resolve os alertas abertos.</summary>
    public async Task<CenarioDemoResposta?> ReporAsync(Guid siloId, CancellationToken ct)
    {
        var alvo = await CarregarAsync(siloId, ct);
        if (alvo is null)
            return null;

        var agora = relogio.GetUtcNow();
        GuardarCenarios(alvo, CenariosDeOutrosSilos(alvo));
        await ResolverAbertosAsync(siloId, agora, ct);

        var geradas = await GerarHistoricoAsync(alvo, agora, ct);
        return await RespostaAsync(alvo, "Saudavel", null, agora, geradas, ct);
    }

    /// <summary>A configuração actual do conector Simulador do silo (para confirmar a reposição mais tarde).</summary>
    public async Task<string?> ConfiguracaoDoSimuladorAsync(Guid siloId, CancellationToken ct) =>
        (await CarregarAsync(siloId, ct))?.Conector.ConfiguracaoJson;

    /// <summary>
    /// Segunda passagem da reposição. O gateway só recebe a configuração nova no pedido seguinte (até 30 s)
    /// e, entretanto, pode ter enviado leituras ainda com o cenário antigo, que abrem um alerta "solto".
    /// Corre uns segundos depois de ReporAsync: volta a gerar o histórico e resolve esses alertas.
    /// Se entretanto alguém activou outro cenário (a configuração mudou), não faz nada.
    /// </summary>
    public async Task ConfirmarReposicaoAsync(Guid siloId, string configuracaoEsperada, CancellationToken ct)
    {
        var alvo = await CarregarAsync(siloId, ct);
        if (alvo is null || alvo.Conector.ConfiguracaoJson != configuracaoEsperada)
            return;

        var agora = relogio.GetUtcNow();
        var resolvidos = await ResolverAbertosAsync(siloId, agora, ct);
        await GerarHistoricoAsync(alvo, agora, ct);
        await analise.AnalisarSiloAsync(siloId, ct);
        log.LogInformation("Demonstração: reposição do silo {Silo} confirmada ({Alertas} alerta(s) solto(s) resolvido(s)).",
            alvo.Silo.Codigo, resolvidos);
    }

    private async Task<int> ResolverAbertosAsync(Guid siloId, DateTimeOffset agora, CancellationToken ct)
    {
        var abertos = await db.Alertas.Where(a => a.SiloId == siloId && a.Estado != EstadoAlerta.Resolvido).ToListAsync(ct);
        foreach (var alerta in abertos)
            alerta.Resolver(NomeUtilizador, TipoAccao.Outra, "Cenário de demonstração reposto (silo saudável).", agora);
        return abertos.Count;
    }

    /// <summary>
    /// No arranque da demonstração, os silos ligados ao simulador podem não ter as 72 h de histórico de que
    /// o motor precisa (primeiro arranque, ou a API esteve parada uns dias). Para esses silos, gera as
    /// últimas 96 h com o simulador. Silos com o histórico completo ficam como estão.
    /// </summary>
    public async Task<int> GerarHistoricoInicialAsync(CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var desde = agora.AddHours(-HorasHistorico);
        var precisaDesde = agora.AddHours(-(MotorAnalise.HorasDeHistoricoNecessarias(new()) + 4));

        var silos = await (
                from m in db.MapeamentosTag
                join c in db.Conectores on m.ConectorId equals c.Id
                join s in db.Sensores on m.SensorId equals s.Id
                join cabo in db.Cabos on s.CaboId equals cabo.Id
                where c.Tipo == TipoConector.Simulador
                select cabo.SiloId)
            .Distinct()
            .ToListAsync(ct);

        var total = 0;
        foreach (var siloId in silos)
        {
            // A leitura mais antiga das últimas 96 h: se for mais recente do que "há 76 h", o histórico está incompleto.
            var maisAntiga = await (
                    from l in db.Leituras
                    join s in db.Sensores on l.SensorId equals s.Id
                    join c in db.Cabos on s.CaboId equals c.Id
                    where c.SiloId == siloId && l.DataHora >= desde
                    select (DateTimeOffset?)l.DataHora)
                .MinAsync(ct);
            if (maisAntiga is not null && maisAntiga <= precisaDesde)
                continue;

            var alvo = await CarregarAsync(siloId, ct);
            if (alvo is not null)
                total += await GerarHistoricoAsync(alvo, agora, ct);
        }
        return total;
    }

    // ---------- Interno ----------

    /// <summary>O silo, os seus sensores e o conector Simulador que os lê.</summary>
    private sealed record Alvo(Silo Silo, Conector Conector, IReadOnlyList<SensorSimulado> Sensores, IReadOnlyDictionary<string, Sensor> PorEndereco);

    private async Task<Alvo?> CarregarAsync(Guid siloId, CancellationToken ct)
    {
        var silo = await db.Silos
            .Include(s => s.Cabos).ThenInclude(c => c.Sensores)
            .FirstOrDefaultAsync(s => s.Id == siloId, ct);
        if (silo is null)
            return null;

        var sensores = silo.Cabos.SelectMany(c => c.Sensores.Select(s => (Cabo: c, Sensor: s))).ToList();
        var ids = sensores.Select(x => x.Sensor.Id).ToList();

        var mapeamentos = await (
                from m in db.MapeamentosTag
                join c in db.Conectores on m.ConectorId equals c.Id
                where ids.Contains(m.SensorId) && c.Tipo == TipoConector.Simulador
                select new { m.SensorId, m.Endereco, m.ConectorId })
            .ToListAsync(ct);

        var conectores = mapeamentos.Select(m => m.ConectorId).Distinct().ToList();
        if (conectores.Count == 0)
            throw new DomainException($"Os sensores do silo {silo.Codigo} não estão ligados a nenhum conector Simulador.");
        if (conectores.Count > 1)
            throw new DomainException($"Os sensores do silo {silo.Codigo} estão repartidos por vários simuladores.");

        var conector = await db.Conectores.FirstAsync(c => c.Id == conectores[0], ct);
        var porSensor = sensores.ToDictionary(x => x.Sensor.Id);

        // Igual ao que o gateway recebe em GET /api/gateway/configuracao: endereço do mapeamento, cabo, nível e silo.
        var simulados = mapeamentos
            .Select(m => new SensorSimulado(m.Endereco, porSensor[m.SensorId].Cabo.Numero, porSensor[m.SensorId].Sensor.Nivel, silo.Codigo))
            .ToList();
        var porEndereco = mapeamentos.ToDictionary(m => m.Endereco, m => porSensor[m.SensorId].Sensor, StringComparer.OrdinalIgnoreCase);

        return new Alvo(silo, conector, simulados, porEndereco);
    }

    /// <summary>Por omissão: cabo 2 (ou o último, se houver menos), a meio da altura. É o sensor do guião.</summary>
    private static string EnderecoAlvo(Alvo alvo, string? pedido)
    {
        if (!string.IsNullOrWhiteSpace(pedido))
        {
            var escolhido = alvo.Sensores.FirstOrDefault(s => string.Equals(s.Endereco, pedido.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw new DomainException($"O silo {alvo.Silo.Codigo} não tem nenhum sensor com o endereço '{pedido}'.");
            return escolhido.Endereco;
        }

        var cabo = Math.Min(2, alvo.Sensores.Max(s => s.Cabo));
        var meio = (alvo.Sensores.Max(s => s.Nivel) + 1) / 2;
        return alvo.Sensores.Where(s => s.Cabo == cabo).OrderBy(s => Math.Abs(s.Nivel - meio)).First().Endereco;
    }

    private static JsonObject Configuracao(Alvo alvo) =>
        JsonNode.Parse(alvo.Conector.ConfiguracaoJson) as JsonObject ?? new JsonObject();

    /// <summary>Os cenários que afectam outros silos ficam; os deste silo saem.</summary>
    private static List<JsonNode> CenariosDeOutrosSilos(Alvo alvo)
    {
        var deste = alvo.Sensores.Select(s => s.Endereco).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existentes = Configuracao(alvo)["cenarios"] as JsonArray ?? [];

        return existentes
            .Where(c => c is JsonObject)
            .Where(c =>
            {
                var endereco = c!["endereco"]?.GetValue<string>();
                var silo = c["silo"]?.GetValue<string>();
                var afectaEste = (endereco is not null && deste.Contains(endereco)) ||
                                 (endereco is null && (silo is null || string.Equals(silo, alvo.Silo.Codigo, StringComparison.OrdinalIgnoreCase)));
                return !afectaEste;
            })
            .Select(c => c!.DeepClone())
            .ToList();
    }

    private static void GuardarCenarios(Alvo alvo, List<JsonNode> cenarios)
    {
        var configuracao = Configuracao(alvo);
        configuracao["cenarios"] = new JsonArray(cenarios.ToArray());
        alvo.Conector.ActualizarConfiguracao(configuracao.ToJsonString());
    }

    /// <summary>Gera as leituras das últimas 96 h com a configuração actual do conector e substitui as existentes.</summary>
    private async Task<int> GerarHistoricoAsync(Alvo alvo, DateTimeOffset agora, CancellationToken ct)
    {
        using var json = JsonDocument.Parse(alvo.Conector.ConfiguracaoJson);
        ConfiguracaoSimulador configuracao;
        try
        {
            configuracao = ConfiguracaoSimuladorJson.Ler(json.RootElement, alvo.Sensores);
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            throw new DomainException($"A configuração do simulador é inválida: {ex.Message}");
        }

        var simulador = new SimuladorConector(configuracao, relogio);
        var fim = new DateTimeOffset(agora.UtcTicks - agora.UtcTicks % IntervaloHistorico.Ticks, TimeSpan.Zero);
        var inicio = fim.AddHours(-HorasHistorico);

        var leituras = new List<Leitura>();
        foreach (var sensor in alvo.Sensores)
        {
            var serie = simulador.GerarSerie(sensor.Endereco, inicio, fim, IntervaloHistorico);
            var entidade = alvo.PorEndereco[sensor.Endereco];
            leituras.AddRange(serie.Select(l => new Leitura(entidade.Id, l.DataHora, l.Valor, QualidadeLeitura.Boa)));
            if (serie.Count > 0)
                entidade.RegistarLeitura(serie[^1].DataHora);
        }

        await gravador.SubstituirAsync(alvo.PorEndereco.Values.Select(s => s.Id).ToList(), inicio, agora, leituras, ct);
        await db.SaveChangesAsync(ct); // configuração do conector e UltimaLeituraEm dos sensores
        return leituras.Count;
    }

    private async Task<CenarioDemoResposta> RespostaAsync(Alvo alvo, string cenario, string? endereco, DateTimeOffset inicio, int geradas, CancellationToken ct)
    {
        var resultado = await analise.AnalisarSiloAsync(alvo.Silo.Id, ct);
        var abertos = await alertas.ListarAsync(FiltroEstadoAlerta.Abertos, null, alvo.Silo.Id, null, 50, ct);
        return new CenarioDemoResposta(alvo.Silo.Codigo, cenario, endereco, inicio, geradas,
            resultado is null ? null : resultado with { Sensores = resultado.Sensores.Where(s => s.Estado != EstadoSensor.Normal).ToList() },
            abertos,
            "O gateway aplica a nova configuração no próximo pedido (30 s em desenvolvimento, 5 min em produção) " +
            "e continua a série a partir daqui. Na análise só aparecem os sensores que não estão normais.");
    }
}
