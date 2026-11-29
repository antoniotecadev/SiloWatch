using SiloWatch.Api.Autenticacao;
using SiloWatch.Application.Acesso;
using SiloWatch.Application.Utilizadores;

namespace SiloWatch.Api.Endpoints;

/// <summary>Semana 4: login (RF-34) e gestão de utilizadores pelo Administrador.</summary>
public static class UtilizadoresEndpoints
{
    public static IEndpointRouteBuilder MapUtilizadores(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Autenticação");

        auth.MapPost("/login",
            async (LoginPedido pedido, IGestaoUtilizadores utilizadores, GeradorTokens tokens, CancellationToken ct) =>
                await utilizadores.VerificarCredenciaisAsync(pedido.Email, pedido.PalavraPasse, ct) is { } u
                    ? Results.Ok(tokens.Criar(u))
                    : Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Não autenticado",
                        detail: "Email ou palavra-passe errados, ou conta desactivada."))
            .AllowAnonymous()
            .WithSummary("Entra com email e palavra-passe; devolve o token (JWT) e o utilizador");

        auth.MapGet("/eu",
            async (IUtilizadorActual actual, IGestaoUtilizadores utilizadores, CancellationToken ct) =>
                actual.Id is { } id && await utilizadores.ObterAsync(id, ct) is { Activo: true } u ? Results.Ok(u) : Results.Unauthorized())
            .RequireAuthorization(Politicas.Utilizador)
            .WithSummary("O utilizador do token, com as unidades a que tem acesso");

        var gestao = app.MapGroup("/api/utilizadores").WithTags("Utilizadores")
            .RequireAuthorization(Politicas.Administracao);

        gestao.MapGet("", async (IGestaoUtilizadores servico, CancellationToken ct) => Results.Ok(await servico.ListarAsync(ct)));

        gestao.MapPost("", async (CriarUtilizadorPedido pedido, IGestaoUtilizadores servico, CancellationToken ct) =>
            {
                var u = await servico.CriarAsync(pedido, ct);
                return Results.Created($"/api/utilizadores/{u.Id}", u);
            })
            .WithSummary("Cria um utilizador. Director, Gestor e Operador precisam de unidades; Técnico e Administrador vêem todas");

        gestao.MapPut("/{utilizadorId:guid}",
            async (Guid utilizadorId, ActualizarUtilizadorPedido pedido, IGestaoUtilizadores servico, CancellationToken ct) =>
                await servico.ActualizarAsync(utilizadorId, pedido, ct) is { } u ? Results.Ok(u) : Results.NotFound())
            .WithSummary("Muda nome, perfil, telefone, unidades, ou desactiva a conta");

        gestao.MapPost("/{utilizadorId:guid}/palavra-passe",
            async (Guid utilizadorId, MudarPalavraPassePedido pedido, IGestaoUtilizadores servico, CancellationToken ct) =>
                await servico.MudarPalavraPasseAsync(utilizadorId, pedido.PalavraPasse, ct) ? Results.NoContent() : Results.NotFound())
            .WithSummary("Define uma palavra-passe nova (e desbloqueia a conta)");

        return app;
    }
}
