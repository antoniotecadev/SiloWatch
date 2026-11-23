using SiloWatch.Connectors;

namespace SiloWatch.Contracts;

/// <summary>
/// Uma leitura pronta a enviar. O gateway já traduziu o endereço (ex.: ns=3;s=Silo1.C1.N1)
/// para o identificador do sensor, usando os mapeamentos que recebeu da API.
/// </summary>
public sealed record LeituraEnvio(Guid SensorId, DateTimeOffset DataHora, double Valor, QualidadeLeitura Qualidade);

/// <summary>
/// Corpo do POST /api/gateway/leituras.
/// LeiturasPendentes = quantas leituras o gateway ainda tem guardadas para além deste lote (RF-11, HU-10).
/// </summary>
public sealed record LoteLeituras(int LeiturasPendentes, IReadOnlyList<LeituraEnvio> Leituras);

/// <summary>
/// Resposta da API a um lote.
/// Gravadas + Duplicadas + Rejeitadas = Recebidas. Duplicadas não é um erro: é o que acontece quando
/// o gateway reenvia um lote que já tinha chegado (idempotência, RNF-07).
/// </summary>
public sealed record ResultadoIngestao(int Recebidas, int Gravadas, int Duplicadas, IReadOnlyList<LeituraRejeitada> Rejeitadas);

/// <summary>Leitura recusada e porquê. Indice = posição no lote enviado.</summary>
public sealed record LeituraRejeitada(int Indice, Guid SensorId, string Motivo);
