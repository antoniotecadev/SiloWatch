using SiloWatch.Application.Acesso;
using SiloWatch.Api.Autenticacao;
using SiloWatch.Application.Cadastros;
using SiloWatch.Domain.Parametros;

namespace SiloWatch.Api.Endpoints;

public static class CadastrosEndpoints
{
    public static IEndpointRouteBuilder MapCadastros(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Cadastros").RequireAuthorization(Politicas.Utilizador);

        // Clientes
        api.MapGet("/clientes", async (CadastroService servico, CancellationToken ct) =>
            Results.Ok(await servico.ListarClientesAsync(ct)));

        api.MapPost("/clientes", async (CriarClientePedido pedido, CadastroService servico, CancellationToken ct) =>
        {
            var cliente = await servico.CriarClienteAsync(pedido, ct);
            return Results.Created($"/api/clientes/{cliente.Id}", cliente);
        }).RequireAuthorization(Politicas.Administracao);

        // Unidades
        api.MapGet("/clientes/{clienteId:guid}/unidades", async (Guid clienteId, CadastroService servico, CancellationToken ct) =>
            await servico.ListarUnidadesAsync(clienteId, ct) is { } unidades ? Results.Ok(unidades) : Results.NotFound())
            .ComAcesso(Recurso.Cliente, "clienteId");

        api.MapPost("/clientes/{clienteId:guid}/unidades",
            async (Guid clienteId, CriarUnidadePedido pedido, CadastroService servico, CancellationToken ct) =>
                await servico.CriarUnidadeAsync(clienteId, pedido, ct) is { } unidade
                    ? Results.Created($"/api/unidades/{unidade.Id}", unidade)
                    : Results.NotFound())
            .RequireAuthorization(Politicas.Tecnico);

        // Tipos de grão
        api.MapGet("/tipos-grao", async (CadastroService servico, CancellationToken ct) =>
            Results.Ok(await servico.ListarTiposGraoAsync(ct)));

        api.MapPost("/tipos-grao", async (CriarTipoGraoPedido pedido, CadastroService servico, CancellationToken ct) =>
        {
            var tipo = await servico.CriarTipoGraoAsync(pedido, ct);
            return Results.Created($"/api/tipos-grao/{tipo.Id}", tipo);
        }).RequireAuthorization(Politicas.Tecnico);

        // Silos
        api.MapGet("/unidades/{unidadeId:guid}/silos", async (Guid unidadeId, CadastroService servico, CancellationToken ct) =>
            await servico.ListarSilosAsync(unidadeId, ct) is { } silos ? Results.Ok(silos) : Results.NotFound())
            .ComAcesso(Recurso.Unidade, "unidadeId");

        api.MapPost("/unidades/{unidadeId:guid}/silos",
            async (Guid unidadeId, CriarSiloPedido pedido, CadastroService servico, CancellationToken ct) =>
                await servico.CriarSiloAsync(unidadeId, pedido, ct) is { } silo
                    ? Results.Created($"/api/silos/{silo.Id}", silo)
                    : Results.NotFound())
            .RequireAuthorization(Politicas.Tecnico)
            .ComAcesso(Recurso.Unidade, "unidadeId");

        api.MapGet("/silos/{siloId:guid}", async (Guid siloId, CadastroService servico, CancellationToken ct) =>
            await servico.ObterSiloAsync(siloId, ct) is { } silo ? Results.Ok(silo) : Results.NotFound())
            .ComAcesso(Recurso.Silo, "siloId");

        // Parâmetros por silo
        api.MapGet("/parametros/chaves", () => Results.Ok(CatalogoParametros.Chaves));

        api.MapGet("/silos/{siloId:guid}/parametros", async (Guid siloId, CadastroService servico, CancellationToken ct) =>
            await servico.ObterParametrosSiloAsync(siloId, ct) is { } p ? Results.Ok(p) : Results.NotFound())
            .ComAcesso(Recurso.Silo, "siloId");

        api.MapPut("/silos/{siloId:guid}/parametros/{chave}",
            async (Guid siloId, string chave, DefinirParametroPedido pedido, CadastroService servico, CancellationToken ct) =>
                await servico.DefinirParametroSiloAsync(siloId, chave, pedido.Valor, ct) is { } p ? Results.Ok(p) : Results.NotFound())
            .RequireAuthorization(Politicas.Gestao)
            .ComAcesso(Recurso.Silo, "siloId");

        api.MapDelete("/silos/{siloId:guid}/parametros/{chave}",
            async (Guid siloId, string chave, CadastroService servico, CancellationToken ct) =>
                await servico.RemoverParametroSiloAsync(siloId, chave, ct) is { } p ? Results.Ok(p) : Results.NotFound())
            .RequireAuthorization(Politicas.Gestao)
            .ComAcesso(Recurso.Silo, "siloId");

        return app;
    }
}
