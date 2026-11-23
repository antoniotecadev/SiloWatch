using Microsoft.Extensions.Options;
using SiloWatch.Contracts;
using SiloWatch.Gateway.Armazenamento;
using SiloWatch.Gateway.Servidor;

namespace SiloWatch.Gateway.Trabalho;

/// <summary>Resultado de uma tentativa de envio. Ligado = false se a API não estava acessível.</summary>
public sealed record ResultadoEnvio(int Enviadas, bool Ligado);

/// <summary>
/// O "forward" do store and forward (RF-08):
///   1. tira do buffer as leituras mais antigas (um lote);
///   2. envia-as à API;
///   3. SÓ DEPOIS de a API confirmar, apaga-as do buffer.
/// Se a ligação cair a meio, o lote fica no buffer e é reenviado mais tarde. Se a resposta se perder e o
/// lote for reenviado, a API reconhece-o e não duplica nada (RNF-07). É por isso que nenhuma leitura se perde.
/// </summary>
public sealed class ServicoEnvio(
    BufferLeituras buffer,
    IClienteServidor servidor,
    IOptionsMonitor<OpcoesGateway> opcoes,
    ILogger<ServicoEnvio> log)
{
    /// <summary>Envia lotes até o buffer ficar vazio ou a ligação falhar.</summary>
    public async Task<ResultadoEnvio> EnviarPendentesAsync(CancellationToken ct)
    {
        var enviadas = 0;
        while (!ct.IsCancellationRequested)
        {
            var lote = await buffer.ObterLoteAsync(opcoes.CurrentValue.TamanhoLote, ct);
            if (lote.Count == 0)
                return new ResultadoEnvio(enviadas, Ligado: true);

            var restantes = await buffer.ContarAsync(ct) - lote.Count;
            ResultadoIngestao resultado;
            try
            {
                resultado = await servidor.EnviarAsync(new LoteLeituras(restantes, lote.Select(l => l.Leitura).ToList()), ct);
            }
            catch (ServidorIndisponivelException ex)
            {
                log.LogWarning("Envio adiado: {Motivo} Ficam {Pendentes} leituras no buffer.", ex.Message, restantes + lote.Count);
                return new ResultadoEnvio(enviadas, Ligado: false);
            }

            // Rejeitadas = a API nunca as vai aceitar (ex.: sensor apagado). Reenviar não adianta, por isso
            // saem do buffer na mesma; ficam registadas no log para o técnico investigar.
            foreach (var r in resultado.Rejeitadas.Take(5))
                log.LogWarning("Leitura rejeitada pela API (sensor {Sensor}): {Motivo}", r.SensorId, r.Motivo);

            await buffer.RemoverAsync(lote.Select(l => l.Id).ToList(), ct);
            enviadas += lote.Count;
            log.LogInformation("Lote enviado: {Gravadas} gravadas, {Duplicadas} já existiam, {Rejeitadas} rejeitadas; faltam {Restantes}.",
                resultado.Gravadas, resultado.Duplicadas, resultado.Rejeitadas.Count, restantes);
        }

        return new ResultadoEnvio(enviadas, Ligado: true);
    }

    /// <summary>Lote vazio: diz à API "estou vivo" e quantas leituras tenho pendentes.</summary>
    public async Task<bool> EnviarSinalDeVidaAsync(CancellationToken ct)
    {
        try
        {
            await servidor.EnviarAsync(new LoteLeituras(await buffer.ContarAsync(ct), []), ct);
            return true;
        }
        catch (ServidorIndisponivelException ex)
        {
            log.LogDebug("Sinal de vida falhou: {Motivo}", ex.Message);
            return false;
        }
    }
}
