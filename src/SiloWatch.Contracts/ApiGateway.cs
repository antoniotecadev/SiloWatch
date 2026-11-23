using System.Text.Json;
using System.Text.Json.Serialization;

namespace SiloWatch.Contracts;

/// <summary>Rotas e cabeçalhos que o gateway usa para falar com a API.</summary>
public static class ApiGateway
{
    /// <summary>Cabeçalho HTTP com a chave do gateway (RNF-05).</summary>
    public const string CabecalhoChave = "X-Api-Key";

    /// <summary>GET: o gateway pede a sua configuração (conectores e mapeamentos).</summary>
    public const string RotaConfiguracao = "/api/gateway/configuracao";

    /// <summary>POST: o gateway envia um lote de leituras (também serve de sinal de vida, com lista vazia).</summary>
    public const string RotaLeituras = "/api/gateway/leituras";

    /// <summary>Máximo de leituras num pedido. Lotes maiores são recusados com 400.</summary>
    public const int MaximoLeiturasPorLote = 5000;

    /// <summary>Opções de JSON iguais nos dois lados: camelCase e enums como texto ("OpcUa", não 1).</summary>
    public static JsonSerializerOptions OpcoesJson { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
}
