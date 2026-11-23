using System.Text.Json;

namespace SiloWatch.Connectors.OpcUa;

/// <summary>
/// Configuração de um conector OPC UA (vem do JSON guardado na API). Exemplo:
/// <code>
/// { "url": "opc.tcp://192.168.0.20:4840", "usarSeguranca": false, "aceitarCertificadosNaoConfiaveis": true }
/// </code>
/// </summary>
public sealed record OpcoesOpcUa
{
    /// <summary>Endereço do servidor OPC UA (um PLC S7-1500, o WinCC, ou um servidor de simulação).</summary>
    public required string Url { get; init; }

    /// <summary>
    /// true = só aceita ligações cifradas e assinadas (o recomendado numa fábrica real).
    /// false = aceita SecurityPolicy None, útil com servidores de simulação.
    /// </summary>
    public bool UsarSeguranca { get; init; }

    /// <summary>Aceitar o certificado do servidor sem o ter na lista de confiança. Só para testes.</summary>
    public bool AceitarCertificadosNaoConfiaveis { get; init; }

    /// <summary>Utilizador OPC UA (opcional). Deve ter só permissões de leitura no servidor.</summary>
    public string? Utilizador { get; init; }
    public string? PalavraPasse { get; init; }

    public int TimeoutSegundos { get; init; } = 15;

    /// <summary>Pasta onde ficam os certificados do cliente (PKI).</summary>
    public string PastaCertificados { get; init; } = "pki";

    public static OpcoesOpcUa Ler(JsonElement json, string pastaCertificados)
    {
        OpcoesOpcUa? opcoes;
        try
        {
            opcoes = json.ValueKind == JsonValueKind.Object
                ? json.Deserialize<OpcoesOpcUa>(new JsonSerializerOptions(JsonSerializerDefaults.Web))
                : null;
        }
        catch (JsonException)
        {
            opcoes = null; // ex.: falta o campo obrigatório "url"
        }

        if (opcoes is null || string.IsNullOrWhiteSpace(opcoes.Url))
            throw new FormatException("A configuração OPC UA precisa do campo 'url', por exemplo \"opc.tcp://localhost:50000\".");
        if (!opcoes.Url.StartsWith("opc.tcp://", StringComparison.OrdinalIgnoreCase))
            throw new FormatException("O url OPC UA tem de começar por opc.tcp://");

        return opcoes with { PastaCertificados = pastaCertificados };
    }
}
