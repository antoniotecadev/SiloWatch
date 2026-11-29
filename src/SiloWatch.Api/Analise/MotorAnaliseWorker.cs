using SiloWatch.Application.Analise;

namespace SiloWatch.Api.Analise;

/// <summary>
/// Corre o motor de análise em segundo plano (RF-14), dentro do processo da API (ver ADR 0008):
///  - sempre que a ingestão recebe leituras novas de um silo (FilaAnalise);
///  - de N em N minutos para todos os silos (Analise:IntervaloMinutos, 60 por omissão). É esta ronda que
///    apanha um sensor que deixou de enviar, porque aí não chega nenhum lote.
/// Cada análise usa o seu próprio scope (DbContext novo) e um erro num silo não pára os outros.
/// </summary>
public sealed class MotorAnaliseWorker(
    FilaAnalise fila,
    IServiceScopeFactory scopes,
    IConfiguration configuracao,
    ILogger<MotorAnaliseWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!configuracao.GetValue("Analise:Activo", true))
        {
            log.LogInformation("Motor de análise desactivado (Analise:Activo = false).");
            return;
        }

        var intervalo = TimeSpan.FromMinutes(Math.Clamp(configuracao.GetValue("Analise:IntervaloMinutos", 60.0), 1, 24 * 60));
        log.LogInformation("Motor de análise activo: a cada lote recebido e de {Intervalo} em {Intervalo} minutos.",
            intervalo.TotalMinutes, intervalo.TotalMinutes);

        var periodico = RondasPeriodicasAsync(intervalo, ct);

        await foreach (var siloId in fila.LerAsync(ct))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var servico = scope.ServiceProvider.GetRequiredService<AnaliseService>();
                await servico.AnalisarSiloAsync(siloId, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                log.LogError(ex, "A análise do silo {Silo} falhou.", siloId);
            }
        }

        await periodico;
    }

    /// <summary>A primeira ronda é logo no arranque; depois, de intervalo em intervalo.</summary>
    private async Task RondasPeriodicasAsync(TimeSpan intervalo, CancellationToken ct)
    {
        using var temporizador = new PeriodicTimer(intervalo);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var servico = scope.ServiceProvider.GetRequiredService<AnaliseService>();
                fila.Pedir(await servico.IdsDosSilosAsync(ct));
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Não foi possível agendar a ronda de análise.");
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
