using SiloWatch.Application.Cadastros;
using SiloWatch.Domain.Parametros;

namespace SiloWatch.Api.Endpoints;

public static class CadastrosEndpoints
{
    public static IEndpointRouteBuilder MapCadastros(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Cadastros");

        // Clientes
        api.MapGet("/clientes", async (CadastroService servico, CancellationToken ct) =>
            Results.Ok(await servico.ListarClientesAsync(ct)));

        api.MapPost("/clientes", async (CriarClientePedido pedido, CadastroService servico, CancellationToken ct) =>
        {
            var cliente = await servico.CriarClienteAsync(pedido, ct);
            return Results.Created($"/api/clientes/{cliente.Id}", cliente);
        });

        // Unidades
        api.MapGet("/clientes/{clienteId:guid}/unidades", async (Guid clienteId, CadastroService servico, CancellationToken ct) =>
            await servico.ListarUnidadesAsync(clienteId, ct) is { } unidades ? Results.Ok(unidades) : Results.NotFound());

        api.MapPost("/clientes/{clienteId:guid}/unidades",
            async (Guid clienteId, CriarUnidadePedido pedido, CadastroService servico, CancellationToken ct) =>
                await servico.CriarUnidadeAsync(clienteId, pedido, ct) is { } unidade
                    ? Results.Created($"/api/unidades/{unidade.Id}", unidade)
                    : Results.NotFound());

        // Tipos de grão
        api.MapGet("/tipos-grao", async (CadastroService servico, CancellationToken ct) =>
            Results.Ok(await servico.ListarTiposGraoAsync(ct)));

        api.MapPost("/tipos-grao", async (CriarTipoGraoPedido pedido, CadastroService servico, CancellationToken ct) =>
        {
            var tipo = await servico.CriarTipoGraoAsync(pedido, ct);
            return Results.Created($"/api/tipos-grao/{tipo.Id}", tipo);
        });

        // Silos
        api.MapGet("/unidades/{unidadeId:guid}/silos", async (Guid unidadeId, CadastroService servico, CancellationToken ct) =>
            await servico.ListarSilosAsync(unidadeId, ct) is { } silos ? Results.Ok(silos) : Results.NotFound());

        api.MapPost("/unidades/{unidadeId:guid}/silos",
            async (Guid unidadeId, CriarSiloPedido pedido, CadastroService servico, CancellationToken ct) =>
                await servico.CriarSiloAsync(unidadeId, pedido, ct) is { } silo
                    ? Results.Created($"/api/silos/{silo.Id}", silo)
                    : Results.NotFound());

        api.MapGet("/silos/{siloId:guid}", async (Guid siloId, CadastroService servico, CancellationToken ct) =>
            await servico.ObterSiloAsync(siloId, ct) is { } silo ? Results.Ok(silo) : Results.NotFound());

        // Parâmetros por silo
        api.MapGet("/parametros/chaves", () => Results.Ok(CatalogoParametros.Chaves));

        api.MapGet("/silos/{siloId:guid}/parametros", async (Guid siloId, CadastroService servico, CancellationToken ct) =>
            await servico.ObterParametrosSiloAsync(siloId, ct) is { } p ? Results.Ok(p) : Results.NotFound());

        api.MapPut("/silos/{siloId:guid}/parametros/{chave}",
            async (Guid siloId, string chave, DefinirParametroPedido pedido, CadastroService servico, CancellationToken ct) =>
                await servico.DefinirParametroSiloAsync(siloId, chave, pedido.Valor, ct) is { } p ? Results.Ok(p) : Results.NotFound());

        api.MapDelete("/silos/{siloId:guid}/parametros/{chave}",
            async (Guid siloId, string chave, CadastroService servico, CancellationToken ct) =>
                await servico.RemoverParametroSiloAsync(siloId, chave, ct) is { } p ? Results.Ok(p) : Results.NotFound());

        return app;
    }
}
