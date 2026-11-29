using SiloWatch.Domain.Entidades;

namespace SiloWatch.Domain.Analise;

/// <summary>
/// Um sensor com o seu histórico recente, pronto a analisar.
/// Leituras: as do período de análise, sem as de qualidade "Má" (o equipamento disse que não prestam).
/// JaTeveLeituras: false para um sensor que nunca recebeu dados (ex.: silo ainda sem gateway).
/// </summary>
public sealed record SensorParaAnalise(
    Guid SensorId,
    string Endereco,
    int Cabo,
    int Nivel,
    IReadOnlyList<PontoSerie> Leituras,
    bool JaTeveLeituras);

/// <summary>
/// Uma regra que disparou num sensor, com a explicação em linguagem simples (RF-18).
/// Para RN-04 (sensor avariado) a severidade é sempre Atencao e o alerta é técnico.
/// </summary>
public sealed record Ocorrencia(RegraAnalise Regra, SeveridadeAlerta Severidade, string Explicacao)
{
    public CategoriaAlerta Categoria =>
        Regra == RegraAnalise.SensorAvariado ? CategoriaAlerta.Tecnico : CategoriaAlerta.Operacional;
}

/// <summary>Resultado do motor para um sensor (RF-15).</summary>
public sealed record ResultadoSensor(
    Guid SensorId,
    string Endereco,
    int Cabo,
    int Nivel,
    EstadoSensor Estado,
    DateTimeOffset? UltimaLeituraEm,
    double? Temperatura,
    double? VelocidadeGrausDia,
    double? DiasAteCritico,
    double? MediaVizinhos,
    IReadOnlyList<Ocorrencia> Ocorrencias)
{
    /// <summary>Válido = conta para o índice de risco (não está avariado nem sem dados) (RF-17).</summary>
    public bool Valido => Estado is EstadoSensor.Normal or EstadoSensor.Atencao or EstadoSensor.Critico;
}

/// <summary>
/// Resultado do motor para um silo (RF-16).
/// DadosAte: a hora da leitura mais recente do silo. As janelas de análise contam a partir daqui, e não
/// de "agora", para que um atraso do gateway (internet em baixo) não pareça uma avaria de todos os sensores.
/// SemComunicacao: o silo inteiro não envia dados há mais do que o normal (problema de ligação, não de sensores).
/// </summary>
public sealed record ResultadoAnaliseSilo(
    Guid SiloId,
    string Codigo,
    DateTimeOffset CalculadoEm,
    DateTimeOffset? DadosAte,
    bool SemComunicacao,
    int IndiceRisco,
    EstadoSilo Estado,
    int SensoresValidos,
    int SensoresAtencao,
    int SensoresCriticos,
    int SensoresAvariados,
    int SensoresSemDados,
    double? DiasAteCritico,
    IReadOnlyList<ResultadoSensor> Sensores);
