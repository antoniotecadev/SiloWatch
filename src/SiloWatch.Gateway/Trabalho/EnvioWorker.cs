using Microsoft.Extensions.Options;
using SiloWatch.Gateway.Armazenamento;

namespace SiloWatch.Gateway.Trabalho;

/// <summary>
/// Tarefa de fundo que esvazia o buffer para a API.
/// Corre separada da recolha: se a internet cair, a recolha continua e só esta tarefa espera.
///
/// Quando a API não responde, espera cada vez mais antes de tentar de novo (5 s, 10 s, 20 s... até 5 min).
/// Isto chama-se "exponential backoff" e evita martelar um servidor que já está com problemas.
/// </summary>
public sealed class EnvioWorker(
    ServicoEnvio envio,
    BufferLeituras buffer,
    IOptionsMonitor<OpcoesGateway> opcoes,
    TimeProvider relogio,
    ILogger<EnvioWorker> log) : BackgroundService
{
    private static readonly TimeSpan EsperaInicial = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan EsperaMaxima = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan IntervaloLimpeza = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var falhasSeguidas = 0;
        var ultimoContacto = DateTimeOffset.MinValue;
        var ultimaLimpeza = DateTimeOffset.MinValue;

        while (!ct.IsCancellationRequested)
        {
            var o = opcoes.CurrentValue;
            TimeSpan espera;

            try
            {
                var resultado = await envio.EnviarPendentesAsync(ct);
                if (resultado.Ligado)
                {
                    if (falhasSeguidas > 0)
                        log.LogInformation("Ligação à API restabelecida.");
                    falhasSeguidas = 0;

                    if (resultado.Enviadas > 0)
                        ultimoContacto = relogio.GetUtcNow();
                    else if (relogio.GetUtcNow() - ultimoContacto >= TimeSpan.FromSeconds(o.IntervaloSinalVidaSegundos)
                             && await envio.EnviarSinalDeVidaAsync(ct))
                        ultimoContacto = relogio.GetUtcNow();

                    espera = TimeSpan.FromSeconds(o.IntervaloEnvioSegundos);
                }
                else
                {
                    falhasSeguidas++;
                    espera = TimeSpan.FromTicks(Math.Min(
                        EsperaMaxima.Ticks,
                        EsperaInicial.Ticks * (1L << Math.Min(falhasSeguidas - 1, 10))));
                    log.LogInformation("Nova tentativa de envio dentro de {Segundos} s.", espera.TotalSeconds);
                }

                if (relogio.GetUtcNow() - ultimaLimpeza >= IntervaloLimpeza)
                {
                    ultimaLimpeza = relogio.GetUtcNow();
                    var descartadas = await buffer.RemoverAntigasAsync(TimeSpan.FromDays(o.RetencaoDias), ct);
                    if (descartadas > 0)
                        log.LogWarning("{Descartadas} leituras com mais de {Dias} dias foram descartadas do buffer.",
                            descartadas, o.RetencaoDias);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Erro inesperado no envio.");
                espera = EsperaMaxima;
            }

            await Task.Delay(espera, relogio, ct);
        }
    }
}
