using System.Text.Json;
using SiloWatch.Connectors;

namespace SiloWatch.Contracts;

/// <summary>
/// Resposta do GET /api/gateway/configuracao: tudo o que o gateway precisa para trabalhar.
/// O gateway guarda uma cópia em disco para continuar a recolher se arrancar sem internet.
/// </summary>
public sealed record ConfiguracaoGateway(
    Guid GatewayId,
    string Nome,
    string Unidade,
    IReadOnlyList<ConfiguracaoConector> Conectores);

/// <summary>
/// Um conector activo. Configuracao é o JSON específico do tipo (URL do OPC UA, cenários do simulador...).
/// </summary>
public sealed record ConfiguracaoConector(
    Guid Id,
    string Nome,
    TipoConector Tipo,
    JsonElement Configuracao,
    IReadOnlyList<ConfiguracaoMapeamento> Mapeamentos);

/// <summary>
/// "O sensor SensorId lê-se no endereço Endereco". Silo, Cabo e Nivel só servem ao simulador
/// (para saber que sensores são vizinhos); os conectores reais ignoram-nos.
/// </summary>
public sealed record ConfiguracaoMapeamento(Guid SensorId, string Endereco, string Silo, int Cabo, int Nivel);
