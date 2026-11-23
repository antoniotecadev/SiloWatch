using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SiloWatch.Domain.Entidades;
using SiloWatch.Domain.Parametros;

namespace SiloWatch.Infrastructure.Persistencia;

/// <summary>
/// Cliente fictício do guião da demonstração: uma moagem de milho em Benguela com 4 silos
/// e uma unidade no Lobito com 2 silos de trigo. Todos os valores são ilustrativos.
/// Cada parte só é criada se ainda não existir, por isso pode correr em todos os arranques.
/// </summary>
public static class DadosDemonstracao
{
    public const string NomeUnidadeBenguela = "Moagem de Benguela";
    public const string NomeGatewayBenguela = "Gateway Benguela";
    public const string NomeConectorSimulador = "Simulador";
    public const string NomeConectorOpcUa = "OPC UA (simulação)";

    public static async Task CarregarAsync(SiloWatchDbContext db, string? chaveGatewayDemo, TimeProvider relogio,
        ILogger logger, CancellationToken ct = default)
    {
        await CarregarCadastrosAsync(db, ct);
        await CarregarAquisicaoAsync(db, chaveGatewayDemo, relogio, logger, ct);
    }

    // ---------- Semana 1: cliente, unidades, silos, cabos e sensores ----------

    private static async Task CarregarCadastrosAsync(SiloWatchDbContext db, CancellationToken ct)
    {
        if (await db.Clientes.AnyAsync(ct))
            return;

        var milho = new TipoGrao("Milho");
        var trigo = new TipoGrao("Trigo");
        var feijao = new TipoGrao("Feijão", new ParametrosAnalise { TemperaturaAtencao = 26, TemperaturaCritica = 30 });
        db.TiposGrao.AddRange(milho, trigo, feijao);

        var cliente = new Cliente("Moagem Exemplo, Lda.", nif: null, contacto: "geral@moagem-exemplo.ao");
        var benguela = new Unidade(cliente.Id, NomeUnidadeBenguela, "Benguela", -12.5763, 13.4055);
        var lobito = new Unidade(cliente.Id, "Armazém do Lobito", "Lobito", -12.3644, 13.5361);
        db.Clientes.Add(cliente);
        db.Unidades.AddRange(benguela, lobito);

        for (var i = 1; i <= 4; i++)
        {
            var silo = new Silo(benguela.Id, $"S{i}", 1000m, TipoSilo.Metalico,
                alturaMetros: 18, potenciaVentiladoresKw: 15, milho.Id);
            silo.GerarCabosESensores(numeroCabos: 6, sensoresPorCabo: 8);
            db.Silos.Add(silo);
        }

        for (var i = 1; i <= 2; i++)
        {
            var silo = new Silo(lobito.Id, $"L{i}", 1500m, TipoSilo.Betao,
                alturaMetros: 22, potenciaVentiladoresKw: 22, trigo.Id);
            silo.GerarCabosESensores(numeroCabos: 8, sensoresPorCabo: 10);
            db.Silos.Add(silo);
        }

        await db.SaveChangesAsync(ct);
    }

    // ---------- Semana 2: gateway de Benguela com o simulador e um conector OPC UA ----------

    /// <summary>
    /// Cria o "Gateway Benguela" com dois conectores:
    ///  - Simulador (activo), com os 192 sensores de Benguela mapeados pelo seu endereço lógico;
    ///  - OPC UA (inactivo, sem mapeamentos), pronto para o teste com o servidor de simulação (ver SEMANA-2.md).
    /// A chave vem da configuração (Demo:ChaveGateway). Se não existir, é gerada uma e escrita no log.
    /// </summary>
    private static async Task CarregarAquisicaoAsync(SiloWatchDbContext db, string? chaveGatewayDemo,
        TimeProvider relogio, ILogger logger, CancellationToken ct)
    {
        if (await db.Gateways.AnyAsync(ct))
            return;

        var benguela = await db.Unidades.FirstOrDefaultAsync(u => u.Nome == NomeUnidadeBenguela, ct);
        if (benguela is null)
            return;

        Gateway gateway;
        if (string.IsNullOrWhiteSpace(chaveGatewayDemo))
        {
            (gateway, var chave) = Gateway.Criar(benguela.Id, NomeGatewayBenguela, relogio.GetUtcNow());
            logger.LogWarning(
                "Gateway de demonstração criado com uma chave aleatória (falta Demo:ChaveGateway). " +
                "Copie-a para Gateway:ChaveApi do gateway: {Chave}", chave);
        }
        else
        {
            gateway = Gateway.CriarComChave(benguela.Id, NomeGatewayBenguela, chaveGatewayDemo, relogio.GetUtcNow());
        }

        var simulador = gateway.AdicionarConector(NomeConectorSimulador, TipoConector.Simulador, """{ "semente": 42 }""");
        gateway.AdicionarConector(NomeConectorOpcUa, TipoConector.OpcUa,
            """{ "url": "opc.tcp://localhost:50000", "usarSeguranca": false, "aceitarCertificadosNaoConfiaveis": true }""");

        var sensores = await (
                from s in db.Sensores
                join c in db.Cabos on s.CaboId equals c.Id
                join si in db.Silos on c.SiloId equals si.Id
                where si.UnidadeId == benguela.Id
                select new { s.Id, s.Endereco })
            .ToListAsync(ct);

        foreach (var sensor in sensores)
            simulador.Mapear(sensor.Id, sensor.Endereco); // para o simulador, o endereço é o lógico
        simulador.Activar();

        db.Gateways.Add(gateway);
        await db.SaveChangesAsync(ct);
    }
}
