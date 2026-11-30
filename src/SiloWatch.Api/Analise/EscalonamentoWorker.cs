using Microsoft.Extensions.Options;
using SiloWatch.Application.Alertas;

namespace SiloWatch.Api.Analise;

/// <summary>
/// "A parte do tempo" do escalonamento (RN-11, RF-22): de minuto a minuto (Escalonamento:IntervaloSegundos)
/// procura alertas críticos ainda não reconhecidos e escala-os ao Gestor (2 h) e ao Director (6 h).
/// Corre na API, como o motor de análise (ADR 0008). Um erro numa passagem não pára as seguintes.
/// </summary>
public sealed class EscalonamentoWorker(IServiceScopeFactory scopes, IOptions<OpcoesEscalonamento> opcoes, ILogger<EscalonamentoWorker> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var o = opcoes.Value;
        if (!o.Activo)
        {
            log.LogInformation("Escalonamento de alertas desactivado (Escalonamento:Activo = false).");
            return;
        }

        log.LogInformation("Escalonamento activo: Gestor ao fim de {Gestor} min, Director ao fim de {Director} min sem reconhecimento.",
            o.MinutosGestor, o.MinutosDirector);
        using var temporizador = new PeriodicTimer(TimeSpan.FromSeconds(Math.Clamp(o.IntervaloSegundos, 5, 3600)));
        while (await AguardarAsync(temporizador, ct))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<EscalonamentoService>().VerificarAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                log.LogError(ex, "A verificação do escalonamento falhou.");
            }
        }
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
