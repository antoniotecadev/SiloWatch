using SiloWatch.Domain.Entidades;
using SiloWatch.Domain.Parametros;

namespace SiloWatch.Application.Cadastros;

// Pedidos (o que chega à API)
public sealed record CriarClientePedido(string Nome, string? Nif, string? Contacto);

public sealed record CriarUnidadePedido(string Nome, string? Localidade, double Latitude, double Longitude);

public sealed record CriarTipoGraoPedido(string Nome, ParametrosAnalise? Parametros);

public sealed record CriarSiloPedido(
    string Codigo,
    decimal CapacidadeToneladas,
    TipoSilo Tipo,
    double AlturaMetros,
    double PotenciaVentiladoresKw,
    Guid TipoGraoId,
    int NumeroCabos,
    int SensoresPorCabo);

public sealed record DefinirParametroPedido(double Valor);

// Respostas (o que a API devolve)
public sealed record ClienteResposta(Guid Id, string Nome, string? Nif, string? Contacto, int NumeroUnidades);

public sealed record UnidadeResposta(Guid Id, Guid ClienteId, string Nome, string Localidade,
    double Latitude, double Longitude, int NumeroSilos);

public sealed record TipoGraoResposta(Guid Id, string Nome, ParametrosAnalise Parametros);

public sealed record SiloResumo(Guid Id, Guid UnidadeId, string Codigo, decimal CapacidadeToneladas,
    TipoSilo Tipo, string TipoGrao, int NumeroCabos, int NumeroSensores);

public sealed record SensorResposta(Guid Id, int Nivel, double AlturaMetros, string Endereco, EstadoSensor Estado);

public sealed record CaboResposta(int Numero, double PosicaoX, double PosicaoY, IReadOnlyList<SensorResposta> Sensores);

public sealed record SiloDetalhe(Guid Id, Guid UnidadeId, string Codigo, decimal CapacidadeToneladas, TipoSilo Tipo,
    double AlturaMetros, double PotenciaVentiladoresKw, string TipoGrao, IReadOnlyList<CaboResposta> Cabos);

public sealed record ParametrosSiloResposta(ParametrosAnalise Efectivos, IReadOnlyDictionary<string, double> Sobreposicoes);
