namespace SiloWatch.Domain.Entidades;

public enum TipoSilo { Metalico, Betao }

public enum TipoSensor { Temperatura, Humidade }

/// <summary>Estado calculado pelo motor de análise (semana 3). Até lá fica SemDados.</summary>
public enum EstadoSensor { SemDados, Normal, Atencao, Critico, Avariado }

/// <summary>
/// De onde vêm as leituras de um conector. Os nomes têm de ser iguais aos de
/// SiloWatch.Connectors.TipoConector, porque é pelo nome que a API e o gateway se entendem (JSON).
/// Um teste garante que os dois enums não se desencontram.
/// </summary>
public enum TipoConector { Simulador, OpcUa, S7, Modbus, Csv }

/// <summary>
/// Confiança na leitura, tal como o conector a reportou. Os nomes têm de ser iguais aos de
/// SiloWatch.Connectors.QualidadeLeitura (um teste garante isso).
/// </summary>
public enum QualidadeLeitura { Boa, Duvidosa, Ma }

/// <summary>Estado da ligação de um gateway, calculado a partir do último contacto (RF-11).</summary>
public enum EstadoLigacao { NuncaLigou, Online, SemLigacao }
