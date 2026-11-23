using System.ComponentModel.DataAnnotations;
using SiloWatch.Contracts;

namespace SiloWatch.Gateway;

/// <summary>
/// Configuração do gateway (secção "Gateway" do appsettings.json ou variáveis de ambiente Gateway__*).
/// Os atributos [Required], [Range]... são validados no arranque: com uma configuração errada,
/// o gateway nem chega a arrancar e diz porquê (em NestJS seria o ConfigModule com um schema Joi/zod).
/// </summary>
public sealed class OpcoesGateway
{
    public const string Seccao = "Gateway";

    /// <summary>Endereço da API central, ex.: https://silowatch.exemplo.ao</summary>
    [Required, Url]
    public string UrlServidor { get; set; } = string.Empty;

    /// <summary>Chave dada pela API quando o gateway foi criado. Nunca vai para o Git (RNF-05).</summary>
    [Required, MinLength(32, ErrorMessage = "Gateway:ChaveApi em falta ou demasiado curta. Use a chave devolvida pela API ao criar o gateway.")]
    public string ChaveApi { get; set; } = string.Empty;

    /// <summary>De quanto em quanto tempo se lêem os sensores. Premissa do projecto: 10 minutos.</summary>
    [Range(5, 86_400)]
    public int IntervaloRecolhaSegundos { get; set; } = 600;

    /// <summary>Espera entre verificações do buffer quando está tudo enviado.</summary>
    [Range(1, 3_600)]
    public int IntervaloEnvioSegundos { get; set; } = 5;

    /// <summary>Sem leituras para enviar, o gateway dá sinal de vida a este ritmo (para o painel o mostrar online).</summary>
    [Range(10, 3_600)]
    public int IntervaloSinalVidaSegundos { get; set; } = 60;

    /// <summary>De quanto em quanto tempo se pede a configuração à API (conectores, mapeamentos, cenários).</summary>
    [Range(10, 86_400)]
    public int IntervaloConfiguracaoSegundos { get; set; } = 300;

    /// <summary>Leituras por pedido HTTP.</summary>
    [Range(1, ApiGateway.MaximoLeiturasPorLote)]
    public int TamanhoLote { get; set; } = 500;

    /// <summary>Leituras mais antigas do que isto são descartadas do buffer. O RNF-06 pede pelo menos 7 dias.</summary>
    [Range(7, 365)]
    public int RetencaoDias { get; set; } = 30;

    [Range(5, 300)]
    public int TimeoutPedidoSegundos { get; set; } = 30;

    /// <summary>Pasta do buffer SQLite, da cópia da configuração e dos certificados OPC UA.</summary>
    [Required]
    public string PastaDados { get; set; } = "dados-gateway";

    /// <summary>
    /// Para a demonstração (passo 6 do guião): true finge que a internet caiu, sem desligar nada.
    /// Pode mudar-se com o gateway a correr: o appsettings.json é relido automaticamente.
    /// </summary>
    public bool SimularSemLigacao { get; set; }
}
