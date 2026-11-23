using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Application.Comum;
using SiloWatch.Contracts;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Gateways;

/// <summary>
/// Casos de uso da aquisição de dados (RF-06, RF-11, HU-09, HU-10):
/// gerir gateways e as suas chaves, conectores, mapeamentos, e servir a configuração ao gateway.
/// Convenção igual à do CadastroService: null = recurso não existe (404); DomainException = regra falhou (400).
/// </summary>
public sealed class GatewayService(IAppDbContext db, TimeProvider relogio)
{
    private const string AvisoChave =
        "Guarde esta chave na configuração do gateway (Gateway:ChaveApi). Não volta a ser mostrada.";

    // ---------- Autenticação (usada pela API em cada pedido do gateway) ----------

    /// <summary>Devolve o Id do gateway dono desta chave, ou null se a chave não existe ou o gateway está desactivado.</summary>
    public async Task<Guid?> AutenticarAsync(string chave, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(chave))
            return null;

        var hash = ChaveApi.Hash(chave);
        return await db.Gateways.AsNoTracking()
            .Where(g => g.ChaveApiHash == hash && g.Activo)
            .Select(g => (Guid?)g.Id)
            .FirstOrDefaultAsync(ct);
    }

    // ---------- Gateways ----------

    public async Task<GatewayCriadoResposta?> CriarGatewayAsync(Guid unidadeId, CriarGatewayPedido pedido, CancellationToken ct)
    {
        if (!await db.Unidades.AnyAsync(u => u.Id == unidadeId, ct))
            return null;

        var (gateway, chave) = Gateway.Criar(unidadeId, pedido.Nome, relogio.GetUtcNow());
        db.Gateways.Add(gateway);
        await db.SaveChangesAsync(ct);
        return new GatewayCriadoResposta(Resumo(gateway, 0), chave, AvisoChave);
    }

    public async Task<IReadOnlyList<GatewayResumo>?> ListarGatewaysAsync(Guid unidadeId, CancellationToken ct)
    {
        if (!await db.Unidades.AnyAsync(u => u.Id == unidadeId, ct))
            return null;

        var gateways = await db.Gateways.AsNoTracking()
            .Where(g => g.UnidadeId == unidadeId)
            .OrderBy(g => g.Nome)
            .Select(g => new { Gateway = g, Conectores = g.Conectores.Count })
            .ToListAsync(ct);

        return gateways.Select(x => Resumo(x.Gateway, x.Conectores)).ToList();
    }

    public async Task<GatewayDetalhe?> ObterGatewayAsync(Guid gatewayId, CancellationToken ct)
    {
        var gateway = await db.Gateways.AsNoTracking()
            .Include(g => g.Conectores).ThenInclude(c => c.Mapeamentos)
            .FirstOrDefaultAsync(g => g.Id == gatewayId, ct);

        return gateway is null
            ? null
            : new GatewayDetalhe(
                Resumo(gateway, gateway.Conectores.Count),
                gateway.Conectores.OrderBy(c => c.Nome).Select(Resposta).ToList());
    }

    /// <summary>Gera uma chave nova; a antiga deixa de funcionar de imediato (RNF-05).</summary>
    public async Task<ChaveGatewayResposta?> RegenerarChaveAsync(Guid gatewayId, CancellationToken ct)
    {
        var gateway = await db.Gateways.FirstOrDefaultAsync(g => g.Id == gatewayId, ct);
        if (gateway is null)
            return null;

        var chave = gateway.RegenerarChave();
        await db.SaveChangesAsync(ct);
        return new ChaveGatewayResposta(gateway.Id, chave, AvisoChave);
    }

    public async Task<GatewayResumo?> DefinirGatewayActivoAsync(Guid gatewayId, bool activo, CancellationToken ct)
    {
        var gateway = await db.Gateways.Include(g => g.Conectores).FirstOrDefaultAsync(g => g.Id == gatewayId, ct);
        if (gateway is null)
            return null;

        if (activo) gateway.Activar(); else gateway.Desactivar();
        await db.SaveChangesAsync(ct);
        return Resumo(gateway, gateway.Conectores.Count);
    }

    // ---------- Conectores ----------

    public async Task<ConectorResposta?> CriarConectorAsync(Guid gatewayId, CriarConectorPedido pedido, CancellationToken ct)
    {
        var gateway = await db.Gateways.Include(g => g.Conectores).FirstOrDefaultAsync(g => g.Id == gatewayId, ct);
        if (gateway is null)
            return null;

        var conector = gateway.AdicionarConector(pedido.Nome, pedido.Tipo, pedido.Configuracao?.GetRawText());
        db.Conectores.Add(conector);
        await db.SaveChangesAsync(ct);
        return Resposta(conector);
    }

    public async Task<ConectorResposta?> ActualizarConfiguracaoAsync(Guid conectorId, JsonElement configuracao, CancellationToken ct)
    {
        var conector = await CarregarConectorAsync(conectorId, ct);
        if (conector is null)
            return null;

        conector.ActualizarConfiguracao(configuracao.GetRawText());
        await db.SaveChangesAsync(ct);
        return Resposta(conector);
    }

    public async Task<ConectorResposta?> DefinirConectorActivoAsync(Guid conectorId, bool activo, CancellationToken ct)
    {
        var conector = await CarregarConectorAsync(conectorId, ct);
        if (conector is null)
            return null;

        if (activo) conector.Activar(); else conector.Desactivar();
        await db.SaveChangesAsync(ct);
        return Resposta(conector);
    }

    // ---------- Mapeamentos (HU-09) ----------

    public async Task<IReadOnlyList<MapeamentoResposta>?> ListarMapeamentosAsync(Guid conectorId, CancellationToken ct)
    {
        if (!await db.Conectores.AnyAsync(c => c.Id == conectorId, ct))
            return null;

        return await (
                from m in db.MapeamentosTag
                join s in db.Sensores on m.SensorId equals s.Id
                where m.ConectorId == conectorId
                orderby s.Endereco
                select new MapeamentoResposta(m.SensorId, s.Endereco, m.Endereco))
            .ToListAsync(ct);
    }

    /// <summary>Define mapeamentos a partir de uma lista "sensor → endereço". Os outros mapeamentos deste conector mantêm-se.</summary>
    public async Task<MapeamentosResultado?> DefinirMapeamentosAsync(Guid conectorId, IReadOnlyList<MapeamentoPedido> pedidos, CancellationToken ct)
    {
        var conector = await CarregarConectorAsync(conectorId, ct);
        if (conector is null)
            return null;

        var sensores = await SensoresDaUnidadeAsync(conector, siloCodigo: null, ct);
        var erros = new List<string>();
        var pares = new List<(Guid SensorId, string Endereco)>();

        foreach (var p in pedidos)
        {
            if (sensores.TryGetValue(p.Sensor?.Trim() ?? string.Empty, out var sensorId))
                pares.Add((sensorId, p.Endereco));
            else
                erros.Add($"Sensor '{p.Sensor}' não existe nesta unidade.");
        }

        if (erros.Count > 0)
            return new MapeamentosResultado(0, 0, erros); // tudo ou nada: não gravamos metade de um ficheiro

        var movidos = await AplicarAsync(conector, pares, ct);
        return new MapeamentosResultado(pares.Count, movidos, []);
    }

    /// <summary>
    /// Importa mapeamentos de um CSV com uma linha por sensor: "sensor;endereço" (HU-09).
    /// Só a PRIMEIRA ";" separa as colunas, porque os endereços OPC UA também têm ";" (ns=3;s=...).
    /// Linhas vazias, linhas começadas por # e um cabeçalho "sensor;endereco" são ignorados.
    /// </summary>
    public async Task<MapeamentosResultado?> ImportarCsvAsync(Guid conectorId, string csv, CancellationToken ct)
    {
        var pedidos = new List<MapeamentoPedido>();
        var erros = new List<string>();
        var numeroLinha = 0;

        foreach (var linhaBruta in csv.Split('\n'))
        {
            numeroLinha++;
            var linha = linhaBruta.Trim();
            if (linha.Length == 0 || linha.StartsWith('#'))
                continue;

            var separador = linha.IndexOf(';');
            if (separador <= 0)
            {
                erros.Add($"Linha {numeroLinha}: formato esperado 'sensor;endereço'.");
                continue;
            }

            var sensor = linha[..separador].Trim();
            var endereco = linha[(separador + 1)..].Trim();
            if (numeroLinha == 1 && sensor.Equals("sensor", StringComparison.OrdinalIgnoreCase))
                continue; // cabeçalho

            pedidos.Add(new MapeamentoPedido(sensor, endereco));
        }

        if (erros.Count > 0)
            return await db.Conectores.AnyAsync(c => c.Id == conectorId, ct) ? new MapeamentosResultado(0, 0, erros) : null;

        return await DefinirMapeamentosAsync(conectorId, pedidos, ct);
    }

    /// <summary>Mapeia todos os sensores de um silo (ou da unidade) segundo um modelo de endereço.</summary>
    public async Task<MapeamentosResultado?> MapearAutomaticamenteAsync(Guid conectorId, MapeamentoAutomaticoPedido pedido, CancellationToken ct)
    {
        var conector = await CarregarConectorAsync(conectorId, ct);
        if (conector is null)
            return null;

        var modelo = string.IsNullOrWhiteSpace(pedido.Modelo) ? "{endereco}" : pedido.Modelo.Trim();
        if (!modelo.Contains("{endereco}", StringComparison.Ordinal))
            throw new DomainException("O modelo tem de conter {endereco}, por exemplo \"ns=3;s={endereco}\".");

        var sensores = await SensoresDaUnidadeAsync(conector, pedido.Silo, ct);
        if (sensores.Count == 0)
            throw new DomainException(pedido.Silo is null
                ? "Esta unidade não tem sensores."
                : $"O silo '{pedido.Silo}' não existe nesta unidade ou não tem sensores.");

        var pares = sensores.Select(s => (s.Value, modelo.Replace("{endereco}", s.Key))).ToList();
        var movidos = await AplicarAsync(conector, pares, ct);
        return new MapeamentosResultado(pares.Count, movidos, []);
    }

    /// <summary>
    /// Grava os mapeamentos. Um sensor só pode estar num conector: se estava noutro, é movido para este.
    /// Mover = apagar o mapeamento antigo e criar o novo; fazemo-lo numa transacção para nunca ficar a meio.
    /// </summary>
    private async Task<int> AplicarAsync(Conector conector, IReadOnlyList<(Guid SensorId, string Endereco)> pares, CancellationToken ct)
    {
        var ids = pares.Select(p => p.SensorId).ToList();
        var movidos = await db.MapeamentosTag
            .CountAsync(m => ids.Contains(m.SensorId) && m.ConectorId != conector.Id, ct);

        foreach (var (sensorId, endereco) in pares)
            conector.Mapear(sensorId, endereco); // valida antes de tocarmos na base de dados

        // Com "EnableRetryOnFailure", uma transacção manual tem de correr dentro da estratégia de execução,
        // para que, se a ligação falhar, a transacção inteira seja repetida (e não só uma parte).
        var estrategia = db.Database.CreateExecutionStrategy();
        await estrategia.ExecuteAsync(async () =>
        {
            await using var transacao = await db.Database.BeginTransactionAsync(ct);
            if (movidos > 0)
                await db.MapeamentosTag
                    .Where(m => ids.Contains(m.SensorId) && m.ConectorId != conector.Id)
                    .ExecuteDeleteAsync(ct);
            await db.SaveChangesAsync(ct);
            await transacao.CommitAsync(ct);
        });

        return movidos;
    }

    /// <summary>Sensores da unidade do conector, por endereço lógico (ex.: "S1.C2.N4" → Id).</summary>
    private async Task<Dictionary<string, Guid>> SensoresDaUnidadeAsync(Conector conector, string? siloCodigo, CancellationToken ct)
    {
        var unidadeId = await db.Gateways.Where(g => g.Id == conector.GatewayId).Select(g => g.UnidadeId).FirstAsync(ct);
        var codigo = siloCodigo?.Trim();

        return await (
                from s in db.Sensores
                join c in db.Cabos on s.CaboId equals c.Id
                join si in db.Silos on c.SiloId equals si.Id
                where si.UnidadeId == unidadeId && (codigo == null || si.Codigo == codigo)
                select new { s.Endereco, s.Id })
            .ToDictionaryAsync(x => x.Endereco, x => x.Id, StringComparer.OrdinalIgnoreCase, ct);
    }

    // ---------- Configuração servida ao gateway ----------

    /// <summary>
    /// O que o gateway recebe no GET /api/gateway/configuracao: os conectores ACTIVOS e os seus mapeamentos.
    /// Conta também como sinal de vida.
    /// </summary>
    public async Task<ConfiguracaoGateway?> ObterConfiguracaoAsync(Guid gatewayId, CancellationToken ct)
    {
        var gateway = await db.Gateways
            .Include(g => g.Unidade)
            .Include(g => g.Conectores)
            .FirstOrDefaultAsync(g => g.Id == gatewayId, ct);
        if (gateway is null)
            return null;

        gateway.RegistarContacto(relogio.GetUtcNow(), gateway.LeiturasPendentes);
        await db.SaveChangesAsync(ct);

        var mapeamentos = await (
                from m in db.MapeamentosTag
                join c in db.Conectores on m.ConectorId equals c.Id
                join s in db.Sensores on m.SensorId equals s.Id
                join cabo in db.Cabos on s.CaboId equals cabo.Id
                join silo in db.Silos on cabo.SiloId equals silo.Id
                where c.GatewayId == gatewayId && c.Activo
                orderby silo.Codigo, cabo.Numero, s.Nivel
                select new { m.ConectorId, Mapeamento = new ConfiguracaoMapeamento(m.SensorId, m.Endereco, silo.Codigo, cabo.Numero, s.Nivel) })
            .ToListAsync(ct);

        var conectores = gateway.Conectores
            .Where(c => c.Activo)
            .OrderBy(c => c.Nome)
            .Select(c => new ConfiguracaoConector(
                c.Id, c.Nome, c.Tipo.ParaContrato(), ParaJson(c.ConfiguracaoJson),
                mapeamentos.Where(m => m.ConectorId == c.Id).Select(m => m.Mapeamento).ToList()))
            .ToList();

        return new ConfiguracaoGateway(gateway.Id, gateway.Nome, gateway.Unidade?.Nome ?? string.Empty, conectores);
    }

    // ---------- Auxiliares ----------

    private Task<Conector?> CarregarConectorAsync(Guid conectorId, CancellationToken ct) =>
        db.Conectores.Include(c => c.Mapeamentos).FirstOrDefaultAsync(c => c.Id == conectorId, ct);

    private GatewayResumo Resumo(Gateway g, int numeroConectores) =>
        new(g.Id, g.UnidadeId, g.Nome, g.Activo, g.EstadoEm(relogio.GetUtcNow()), g.UltimoContactoEm,
            g.LeiturasPendentes, numeroConectores);

    private static ConectorResposta Resposta(Conector c) =>
        new(c.Id, c.GatewayId, c.Nome, c.Tipo, c.Activo, ParaJson(c.ConfiguracaoJson), c.Mapeamentos.Count);

    private static JsonElement ParaJson(string json)
    {
        using var documento = JsonDocument.Parse(json);
        return documento.RootElement.Clone(); // Clone: o elemento sobrevive depois de o documento ser libertado
    }
}
