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

// ---------- Semana 3: motor de análise e alertas ----------

/// <summary>Estado do silo, derivado do índice de risco (RN-05). SemDados = nenhum sensor válido.</summary>
public enum EstadoSilo { SemDados, Normal, Atencao, Critico }

/// <summary>A regra do motor que deu origem a uma ocorrência ou alerta (secção 5 dos requisitos).</summary>
public enum RegraAnalise
{
    /// <summary>RN-01: a temperatura passou um limite absoluto.</summary>
    TemperaturaAbsoluta,
    /// <summary>RN-02: a temperatura está a subir depressa (regressão linear).</summary>
    VelocidadeSubida,
    /// <summary>RN-03: o sensor está muito mais quente do que os vizinhos.</summary>
    ComparacaoVizinhos,
    /// <summary>RN-04: não se pode confiar no sensor.</summary>
    SensorAvariado
}

/// <summary>A ordem importa: Critico &gt; Atencao (usado para escalar um alerta).</summary>
public enum SeveridadeAlerta { Atencao, Critico }

/// <summary>Operacional vai para o gestor e o operador; Tecnico (sensor avariado) vai para a TECNIMIL.</summary>
public enum CategoriaAlerta { Operacional, Tecnico }

/// <summary>Ciclo de vida do alerta (RN-09).</summary>
public enum EstadoAlerta { Novo, Reconhecido, EmTratamento, Resolvido }

/// <summary>O que o operador fez para resolver o alerta (RF-20).</summary>
public enum TipoAccao { Arejamento, Transilagem, Escoamento, Inspeccao, Outra }

/// <summary>Simulada = o canal não está configurado (ou é SMS/WhatsApp, que nesta versão são simulados).</summary>
public enum EstadoNotificacao { Enviada, Simulada, Falhou }

// ---------- Semana 4: utilizadores e perfis ----------

/// <summary>
/// Perfis do RF-34. O Administrador e o Técnico (TECNIMIL) vêem todas as unidades;
/// os outros só vêem as unidades que lhes foram atribuídas (RF-35).
/// </summary>
public enum PerfilUtilizador { Administrador, Director, Gestor, Operador, Tecnico }

// ---------- Semana 5: lotes, meteorologia e arejamento ----------

/// <summary>Um lote fica Esgotado quando já saiu todo o grão dele.</summary>
public enum EstadoLote { Activo, Esgotado }

/// <summary>O que se decidiu sobre uma janela de arejamento recomendada (RF-25).</summary>
public enum EstadoDecisaoArejamento { Aceite, Rejeitada, Executada }

// ---------- Semana 6: escalonamento (RN-11, RF-22) ----------

/// <summary>Até onde um alerta crítico não reconhecido já foi escalado. A ordem importa (Director &gt; Gestor).</summary>
public enum NivelEscalonamento { Nenhum, Gestor, Director }
