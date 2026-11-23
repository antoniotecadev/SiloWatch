namespace SiloWatch.Connectors.Simulador;

/// <summary>Situação que o simulador encena por cima do comportamento normal do grão (RF-07).</summary>
public abstract record Cenario;

/// <summary>
/// Um sensor começa a aquecer a uma velocidade constante a partir de Inicio.
/// Os vizinhos aquecem à mesma velocidade multiplicada por FactorVizinhos.
/// </summary>
public sealed record CenarioPontoQuente(
    string EnderecoOrigem,
    DateTimeOffset Inicio,
    double VelocidadeGrausDia,
    double FactorVizinhos = 0.5) : Cenario;

public enum TipoAvaria
{
    /// <summary>O sensor deixa de responder.</summary>
    SemSinal,
    /// <summary>O sensor fica preso no último valor.</summary>
    ValorParado,
    /// <summary>O sensor devolve valores fisicamente impossíveis.</summary>
    ValoresAbsurdos
}

public sealed record CenarioSensorAvariado(string Endereco, DateTimeOffset Inicio, TipoAvaria Tipo) : Cenario;

/// <summary>
/// A camada de topo aquece lentamente, como acontece com a migração de humidade.
/// Silo = null afecta todos os silos do simulador; caso contrário, só o silo indicado.
/// </summary>
public sealed record CenarioMigracaoHumidade(DateTimeOffset Inicio, double VelocidadeGrausDia = 0.2, string? Silo = null) : Cenario;
