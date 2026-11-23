namespace SiloWatch.Connectors.Simulador;

/// <summary>
/// Um sensor, tal como o simulador o vê: endereço, cabo e nível. O Silo só é preciso quando o mesmo
/// simulador finge vários silos (caso do gateway): sensores de silos diferentes nunca são vizinhos.
/// </summary>
public sealed record SensorSimulado(string Endereco, int Cabo, int Nivel, string Silo = "");

public sealed class ConfiguracaoSimulador
{
    public required IReadOnlyList<SensorSimulado> Sensores { get; init; }

    /// <summary>Temperatura média do grão saudável (°C).</summary>
    public double TemperaturaBase { get; init; } = 24.0;

    /// <summary>Variação dia/noite na camada de topo (°C). No fundo do silo é quase zero.</summary>
    public double AmplitudeDiaria { get; init; } = 1.5;

    /// <summary>Ruído máximo de cada leitura (°C), como num sensor real.</summary>
    public double Ruido { get; init; } = 0.15;

    /// <summary>Mesma semente = mesmas leituras. Torna testes e demonstrações repetíveis.</summary>
    public int Semente { get; init; } = 42;

    public IReadOnlyList<Cenario> Cenarios { get; init; } = [];
}
