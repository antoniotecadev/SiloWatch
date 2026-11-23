using Microsoft.Extensions.Options;

namespace SiloWatch.Gateway.Trabalho;

/// <summary>
/// Tarefa de fundo que lê os sensores a intervalos regulares (10 min por omissão).
/// Um BackgroundService é o equivalente .NET de um @Interval/@Cron do @nestjs/schedule,
/// mas com um ciclo explícito que nós controlamos.
/// </summary>
public sealed class RecolhaWorker(
    ServicoRecolha recolha,
    IOptionsMonitor<OpcoesGateway> opcoes,
    TimeProvider relogio,
    ILogger<RecolhaWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var temporizador = new PeriodicTimer(Intervalo(), relogio);
        log.LogInformation("Recolha a cada {Segundos} s.", Intervalo().TotalSeconds);

        do
        {
            try
            {
                var novas = await recolha.RecolherAsync(ct);
                log.LogInformation("Ronda de recolha: {Novas} leituras novas no buffer.", novas);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Erro inesperado na recolha; tento outra vez na próxima ronda.");
            }

            temporizador.Period = Intervalo(); // se o appsettings mudar, o novo intervalo aplica-se já
        }
        while (await temporizador.WaitForNextTickAsync(ct));
    }

    private TimeSpan Intervalo() => TimeSpan.FromSeconds(opcoes.CurrentValue.IntervaloRecolhaSegundos);
}
