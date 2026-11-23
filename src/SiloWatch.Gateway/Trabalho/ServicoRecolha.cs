using SiloWatch.Contracts;
using SiloWatch.Gateway.Armazenamento;
using SiloWatch.Gateway.Conectores;

namespace SiloWatch.Gateway.Trabalho;

/// <summary>
/// Uma ronda de recolha: pede a cada conector os valores de todos os seus endereços,
/// traduz endereço → sensor e guarda no buffer local. Não fala com a API (isso é o ServicoEnvio),
/// por isso funciona igual com ou sem internet.
/// </summary>
public sealed class ServicoRecolha(GestorConfiguracao gestor, BufferLeituras buffer, ILogger<ServicoRecolha> log)
{
    /// <returns>Quantas leituras novas ficaram no buffer.</returns>
    public async Task<int> RecolherAsync(CancellationToken ct)
    {
        await gestor.ActualizarSeNecessarioAsync(ct);

        var total = 0;
        foreach (var conector in gestor.Conectores)
        {
            try
            {
                var brutas = await conector.Conector.LerAsync(conector.Enderecos, ct);

                var leituras = new List<LeituraEnvio>(brutas.Count);
                foreach (var bruta in brutas)
                    if (conector.SensorPorEndereco.TryGetValue(bruta.Endereco, out var sensorId))
                        leituras.Add(new LeituraEnvio(sensorId, bruta.DataHora, bruta.Valor, bruta.Qualidade));

                var guardadas = await buffer.GuardarAsync(leituras, ct);
                total += guardadas;

                var semResposta = conector.Enderecos.Count - brutas.Count;
                if (semResposta > 0)
                    log.LogWarning("{Conector}: {SemResposta} de {Total} endereços sem resposta nesta ronda.",
                        conector.Nome, semResposta, conector.Enderecos.Count);
                else
                    log.LogDebug("{Conector}: {Guardadas} leituras guardadas.", conector.Nome, guardadas);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Um conector avariado não pode impedir os outros de ler.
                log.LogWarning("Falha a ler o conector {Conector}: {Erro}", conector.Nome, ex.Message);
            }
        }

        return total;
    }
}
