using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Application.Meteorologia;

namespace SiloWatch.Api.Analise;

/// <summary>
/// Mantém a previsão de cada unidade actualizada (RF-23), de hora a hora (Meteorologia:IntervaloMinutos).
/// Assim há sempre uma previsão recente guardada, mesmo que o serviço de meteorologia falhe mais tarde.
/// </summary>
public sealed class MeteorologiaWorker(IServiceScopeFactory scopes, IConfiguration configuracao, ILogger<MeteorologiaWorker> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!configuracao.GetValue("Meteorologia:Activo", true))
            return;

        var intervalo = TimeSpan.FromMinutes(Math.Clamp(configuracao.GetValue("Meteorologia:IntervaloMinutos", 60.0), 5, 24 * 60));
        using var temporizador = new PeriodicTimer(intervalo);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
                var servico = scope.ServiceProvider.GetRequiredService<MeteorologiaService>();
                foreach (var unidade in await db.Unidades.Select(u => u.Id).ToListAsync(ct))
                    await servico.ObterAsync(unidade, ct); // actualiza se a previsão guardada tiver mais de 1 h
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Não foi possível actualizar a meteorologia.");
            }
        }
        while (await AguardarAsync(temporizador, ct));
    }

    private static async Task<bool> AguardarAsync(PeriodicTimer temporizador, CancellationToken ct)
    {
        try
        {
            return await temporizador.WaitForNextTickAsync(ct);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
