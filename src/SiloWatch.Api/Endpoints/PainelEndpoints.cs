using System.Text.Json;
using SiloWatch.Api.Autenticacao;
using SiloWatch.Application.Acesso;
using SiloWatch.Application.Eventos;
using SiloWatch.Application.Painel;

namespace SiloWatch.Api.Endpoints;

/// <summary>Semana 4: dados do dashboard (RF-28 a RF-30) e eventos em tempo real (RNF-11).</summary>
public static class PainelEndpoints
{
    private static readonly TimeSpan IntervaloBatimento = TimeSpan.FromSeconds(15);

    public static IEndpointRouteBuilder MapPainel(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Dashboard").RequireAuthorization(Politicas.Utilizador);

        api.MapGet("/painel", async (PainelService servico, CancellationToken ct) => Results.Ok(await servico.VisaoGeralAsync(ct)))
            .WithSummary("Visão geral: unidades a que tem acesso, estado e risco de cada silo, alertas e gateways");

        api.MapGet("/silos/{siloId:guid}/mapa",
            async (Guid siloId, PainelService servico, CancellationToken ct) =>
                await servico.MapaAsync(siloId, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .ComAcesso(Recurso.Silo, "siloId")
            .WithSummary("Mapa de calor: cabos × níveis, com a temperatura e o estado de cada sensor");

        api.MapGet("/sensores/{sensorId:guid}/grafico",
            async (Guid sensorId, int? horas, PainelService servico, CancellationToken ct) =>
                await servico.GraficoAsync(sensorId, horas, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .ComAcesso(Recurso.Sensor, "sensorId")
            .WithSummary("Gráfico de um sensor: média horária, limites e previsão até ao crítico (72 h por omissão)");

        // Server-Sent Events: uma ligação HTTP que fica aberta e recebe uma linha por evento.
        // Funciona através do BFF do Next.js (ao contrário dos WebSockets do SignalR). Ver ADR 0010.
        api.MapGet("/eventos", async (HttpContext http, CanalEventos canal, ControloAcesso acesso, CancellationToken ct) =>
            {
                var permitidas = await acesso.UnidadesPermitidasAsync(ct);
                http.Response.Headers.ContentType = "text/event-stream";
                http.Response.Headers.CacheControl = "no-cache";
                http.Response.Headers["X-Accel-Buffering"] = "no";

                using var subscricao = canal.Subscrever();
                await http.Response.WriteAsync(": ligado\n\n", ct);
                await http.Response.Body.FlushAsync(ct);

                while (!ct.IsCancellationRequested)
                {
                    using var espera = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    espera.CancelAfter(IntervaloBatimento);
                    try
                    {
                        var evento = await subscricao.Leitor.ReadAsync(espera.Token);
                        if (permitidas is not null && !permitidas.Contains(evento.UnidadeId))
                            continue;
                        var json = JsonSerializer.Serialize(evento, JsonSerializerOptions.Web);
                        await http.Response.WriteAsync($"event: {evento.Tipo}\ndata: {json}\n\n", ct);
                    }
                    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                    {
                        // Batimento: mantém a ligação viva através de proxies que fecham ligações paradas.
                        await http.Response.WriteAsync(": batimento\n\n", ct);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    await http.Response.Body.FlushAsync(ct);
                }
            })
            .ExcludeFromDescription();

        return app;
    }
}
