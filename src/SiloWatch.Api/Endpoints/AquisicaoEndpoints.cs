using SiloWatch.Api.Autenticacao;
using SiloWatch.Application.Gateways;

namespace SiloWatch.Api.Endpoints;

/// <summary>
/// Gestão da aquisição de dados pelo técnico TECNIMIL (RF-06, RF-11, HU-09, HU-10):
/// gateways, chaves, conectores e mapeamentos.
/// Só para o Técnico e o Administrador (que vêem todas as unidades).
/// </summary>
public static class AquisicaoEndpoints
{
    public static IEndpointRouteBuilder MapAquisicao(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Aquisição (gateways e conectores)")
            .RequireAuthorization(Politicas.Tecnico);

        // ---------- Gateways ----------

        api.MapGet("/unidades/{unidadeId:guid}/gateways",
            async (Guid unidadeId, GatewayService servico, CancellationToken ct) =>
                await servico.ListarGatewaysAsync(unidadeId, ct) is { } lista ? Results.Ok(lista) : Results.NotFound())
            .WithSummary("Estado dos gateways da unidade (RF-11)");

        api.MapPost("/unidades/{unidadeId:guid}/gateways",
            async (Guid unidadeId, CriarGatewayPedido pedido, GatewayService servico, CancellationToken ct) =>
                await servico.CriarGatewayAsync(unidadeId, pedido, ct) is { } criado
                    ? Results.Created($"/api/gateways/{criado.Gateway.Id}", criado)
                    : Results.NotFound())
            .WithSummary("Cria um gateway e devolve a chave (só desta vez)");

        api.MapGet("/gateways/{gatewayId:guid}",
            async (Guid gatewayId, GatewayService servico, CancellationToken ct) =>
                await servico.ObterGatewayAsync(gatewayId, ct) is { } detalhe ? Results.Ok(detalhe) : Results.NotFound());

        api.MapPost("/gateways/{gatewayId:guid}/chave",
            async (Guid gatewayId, GatewayService servico, CancellationToken ct) =>
                await servico.RegenerarChaveAsync(gatewayId, ct) is { } chave ? Results.Ok(chave) : Results.NotFound())
            .WithSummary("Gera uma chave nova; a antiga deixa de funcionar");

        api.MapPost("/gateways/{gatewayId:guid}/activar",
            async (Guid gatewayId, GatewayService servico, CancellationToken ct) =>
                await servico.DefinirGatewayActivoAsync(gatewayId, true, ct) is { } g ? Results.Ok(g) : Results.NotFound());

        api.MapPost("/gateways/{gatewayId:guid}/desactivar",
            async (Guid gatewayId, GatewayService servico, CancellationToken ct) =>
                await servico.DefinirGatewayActivoAsync(gatewayId, false, ct) is { } g ? Results.Ok(g) : Results.NotFound())
            .WithSummary("Bloqueia o gateway: a API passa a recusar os seus pedidos");

        // ---------- Conectores ----------

        api.MapPost("/gateways/{gatewayId:guid}/conectores",
            async (Guid gatewayId, CriarConectorPedido pedido, GatewayService servico, CancellationToken ct) =>
                await servico.CriarConectorAsync(gatewayId, pedido, ct) is { } conector
                    ? Results.Created($"/api/conectores/{conector.Id}", conector)
                    : Results.NotFound())
            .WithSummary("Cria um conector (fica inactivo até ser activado)");

        api.MapPut("/conectores/{conectorId:guid}/configuracao",
            async (Guid conectorId, ActualizarConfiguracaoPedido pedido, GatewayService servico, CancellationToken ct) =>
                await servico.ActualizarConfiguracaoAsync(conectorId, pedido.Configuracao, ct) is { } c ? Results.Ok(c) : Results.NotFound())
            .WithSummary("Altera a configuração (ex.: URL OPC UA, cenários do simulador)");

        api.MapPost("/conectores/{conectorId:guid}/activar",
            async (Guid conectorId, GatewayService servico, CancellationToken ct) =>
                await servico.DefinirConectorActivoAsync(conectorId, true, ct) is { } c ? Results.Ok(c) : Results.NotFound());

        api.MapPost("/conectores/{conectorId:guid}/desactivar",
            async (Guid conectorId, GatewayService servico, CancellationToken ct) =>
                await servico.DefinirConectorActivoAsync(conectorId, false, ct) is { } c ? Results.Ok(c) : Results.NotFound());

        // ---------- Mapeamentos (HU-09) ----------

        api.MapGet("/conectores/{conectorId:guid}/mapeamentos",
            async (Guid conectorId, GatewayService servico, CancellationToken ct) =>
                await servico.ListarMapeamentosAsync(conectorId, ct) is { } lista ? Results.Ok(lista) : Results.NotFound());

        api.MapPut("/conectores/{conectorId:guid}/mapeamentos",
            async (Guid conectorId, List<MapeamentoPedido> pedidos, GatewayService servico, CancellationToken ct) =>
                Resultado(await servico.DefinirMapeamentosAsync(conectorId, pedidos, ct)))
            .WithSummary("Mapeia sensores a endereços: [{ sensor: \"S1.C1.N1\", endereco: \"ns=3;s=...\" }]");

        api.MapPost("/conectores/{conectorId:guid}/mapeamentos/csv",
            async (Guid conectorId, HttpRequest pedido, GatewayService servico, CancellationToken ct) =>
            {
                using var leitor = new StreamReader(pedido.Body);
                var csv = await leitor.ReadToEndAsync(ct);
                return Resultado(await servico.ImportarCsvAsync(conectorId, csv, ct));
            })
            .Accepts<string>("text/csv", "text/plain")
            .WithSummary("Importa mapeamentos de CSV: uma linha 'sensor;endereço' por sensor");

        api.MapPost("/conectores/{conectorId:guid}/mapeamentos/automatico",
            async (Guid conectorId, MapeamentoAutomaticoPedido pedido, GatewayService servico, CancellationToken ct) =>
                Resultado(await servico.MapearAutomaticamenteAsync(conectorId, pedido, ct)))
            .WithSummary("Mapeia todos os sensores de um silo com um modelo de endereço");

        return app;
    }

    /// <summary>null → 404; com erros → 400 com a lista; senão 200.</summary>
    private static IResult Resultado(MapeamentosResultado? resultado) =>
        resultado is null ? Results.NotFound()
        : resultado.Erros.Count > 0 ? Results.BadRequest(resultado)
        : Results.Ok(resultado);
}
