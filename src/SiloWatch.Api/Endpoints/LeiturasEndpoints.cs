using SiloWatch.Application.Acesso;
using SiloWatch.Api.Autenticacao;
using SiloWatch.Application.Leituras;

namespace SiloWatch.Api.Endpoints;

/// <summary>Consultar as leituras que já chegaram à base de dados.</summary>
public static class LeiturasEndpoints
{
    public static IEndpointRouteBuilder MapLeituras(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Leituras").RequireAuthorization(Politicas.Utilizador);

        // Série de um sensor. Sem datas: últimas 24 h. Máximo 31 dias.
        api.MapGet("/sensores/{sensorId:guid}/leituras",
            async (Guid sensorId, DateTimeOffset? desde, DateTimeOffset? ate, LeiturasService servico, CancellationToken ct) =>
                await servico.SerieDoSensorAsync(sensorId, desde, ate, ct) is { } serie ? Results.Ok(serie) : Results.NotFound())
            .ComAcesso(Recurso.Sensor, "sensorId")
            .WithSummary("Histórico de um sensor (inclui o maior intervalo sem leituras)");

        // Último valor de cada sensor de um silo.
        api.MapGet("/silos/{siloId:guid}/leituras/actuais",
            async (Guid siloId, LeiturasService servico, CancellationToken ct) =>
                await servico.ActuaisDoSiloAsync(siloId, ct) is { } lista ? Results.Ok(lista) : Results.NotFound())
            .ComAcesso(Recurso.Silo, "siloId")
            .WithSummary("Valor mais recente de cada sensor do silo");

        return app;
    }
}
