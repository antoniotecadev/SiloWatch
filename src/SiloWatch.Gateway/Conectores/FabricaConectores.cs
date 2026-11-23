using Microsoft.Extensions.Options;
using SiloWatch.Connectors;
using SiloWatch.Connectors.OpcUa;
using SiloWatch.Connectors.Simulador;
using SiloWatch.Contracts;

namespace SiloWatch.Gateway.Conectores;

/// <summary>
/// Transforma a configuração de um conector (vinda da API) num objecto que sabe ler: é aqui que
/// "trocar o simulador pelo OPC UA é mudar uma linha de configuração".
/// O resto do gateway só conhece IConectorLeitura.
/// </summary>
public sealed class FabricaConectores(TimeProvider relogio, ILoggerFactory logs, IOptions<OpcoesGateway> opcoes)
{
    public IConectorLeitura Criar(ConfiguracaoConector configuracao) => configuracao.Tipo switch
    {
        TipoConector.Simulador => new SimuladorConector(
            ConfiguracaoSimuladorJson.Ler(
                configuracao.Configuracao,
                configuracao.Mapeamentos.Select(m => new SensorSimulado(m.Endereco, m.Cabo, m.Nivel, m.Silo)).ToList()),
            relogio),

        TipoConector.OpcUa => new OpcUaConector(
            OpcoesOpcUa.Ler(configuracao.Configuracao, Path.Combine(opcoes.Value.PastaDados, "pki")),
            relogio,
            logs),

        _ => throw new NotSupportedException(
            $"O conector {configuracao.Tipo} ainda não está implementado (previsto para a versão 2).")
    };
}
