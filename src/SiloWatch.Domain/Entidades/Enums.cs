namespace SiloWatch.Domain.Entidades;

public enum TipoSilo { Metalico, Betao }

public enum TipoSensor { Temperatura, Humidade }

/// <summary>Estado calculado pelo motor de análise (semana 3). Até lá fica SemDados.</summary>
public enum EstadoSensor { SemDados, Normal, Atencao, Critico, Avariado }
