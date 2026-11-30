using SiloWatch.Api.Autenticacao;
using SiloWatch.Application.Auditoria;

namespace SiloWatch.Api.Endpoints;

/// <summary>Semana 6: registo de auditoria (RF-36). Só para o Administrador e o Técnico.</summary>
public static class AuditoriaEndpoints
{
    public static IEndpointRouteBuilder MapAuditoria(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/auditoria").WithTags("Auditoria").RequireAuthorization(Politicas.Tecnico);

        api.MapGet("", async (DateTimeOffset? desde, DateTimeOffset? ate, Guid? siloId, string? entidade, string? utilizador,
                    string? texto, int? limite, AuditoriaService servico, CancellationToken ct) =>
                Results.Ok(await servico.ListarAsync(desde, ate, siloId, entidade, utilizador, texto, limite, ct)))
            .WithSummary("Quem mudou o quê e quando: parâmetros, conectores, gateways, utilizadores, entradas e saídas de grão");

        api.MapGet("/entidades", async (AuditoriaService servico, CancellationToken ct) => Results.Ok(await servico.EntidadesAsync(ct)))
            .WithSummary("Tipos de alteração registados (para filtrar)");

        return app;
    }
}
