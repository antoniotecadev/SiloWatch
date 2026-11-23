using System.Text.Json;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Gateways;

// ---------- Pedidos ----------

public sealed record CriarGatewayPedido(string Nome);

/// <summary>Configuracao é opcional; se faltar, fica {}.</summary>
public sealed record CriarConectorPedido(string Nome, TipoConector Tipo, JsonElement? Configuracao);

public sealed record ActualizarConfiguracaoPedido(JsonElement Configuracao);

/// <summary>Sensor = endereço lógico do sensor na unidade (ex.: S1.C2.N4). Endereco = onde se lê na fonte.</summary>
public sealed record MapeamentoPedido(string Sensor, string Endereco);

/// <summary>
/// Mapeia vários sensores de uma vez. Silo = código do silo (ex.: S4); se faltar, usa todos os silos da unidade.
/// Modelo = como construir o endereço; {endereco} é substituído pelo endereço lógico do sensor.
/// Exemplo para o simulador: "{endereco}". Para o OPC PLC: "nsu=http://microsoft.com/Opc/OpcPlc/;s={endereco}".
/// </summary>
public sealed record MapeamentoAutomaticoPedido(string? Silo, string? Modelo);

// ---------- Respostas ----------

/// <summary>Estado de um gateway para o painel técnico (RF-11, HU-10).</summary>
public sealed record GatewayResumo(
    Guid Id,
    Guid UnidadeId,
    string Nome,
    bool Activo,
    EstadoLigacao Estado,
    DateTimeOffset? UltimoContactoEm,
    int LeiturasPendentes,
    int NumeroConectores);

/// <summary>A chave só aparece nesta resposta. Depois disso, só existe o hash.</summary>
public sealed record GatewayCriadoResposta(GatewayResumo Gateway, string Chave, string Aviso);

public sealed record ChaveGatewayResposta(Guid GatewayId, string Chave, string Aviso);

public sealed record ConectorResposta(
    Guid Id,
    Guid GatewayId,
    string Nome,
    TipoConector Tipo,
    bool Activo,
    JsonElement Configuracao,
    int NumeroMapeamentos);

public sealed record GatewayDetalhe(GatewayResumo Gateway, IReadOnlyList<ConectorResposta> Conectores);

public sealed record MapeamentoResposta(Guid SensorId, string Sensor, string Endereco);

/// <summary>Resultado de importar ou definir mapeamentos. Movidos = sensores que estavam noutro conector.</summary>
public sealed record MapeamentosResultado(int Mapeados, int Movidos, IReadOnlyList<string> Erros);
