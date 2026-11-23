using SiloWatch.Domain.Comum;

namespace SiloWatch.Domain.Parametros;

/// <summary>
/// Lista dos parâmetros que podem ser sobrepostos por silo, com a forma de ler e escrever cada um.
/// Evita reflexão e garante que só existem chaves conhecidas.
/// </summary>
public static class CatalogoParametros
{
    private static readonly Dictionary<string, (Func<ParametrosAnalise, double> Ler, Action<ParametrosAnalise, double> Escrever)> Entradas =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [nameof(ParametrosAnalise.TemperaturaAtencao)] = (p => p.TemperaturaAtencao, (p, v) => p.TemperaturaAtencao = v),
            [nameof(ParametrosAnalise.TemperaturaCritica)] = (p => p.TemperaturaCritica, (p, v) => p.TemperaturaCritica = v),
            [nameof(ParametrosAnalise.VelocidadeAtencao)] = (p => p.VelocidadeAtencao, (p, v) => p.VelocidadeAtencao = v),
            [nameof(ParametrosAnalise.VelocidadeCritica)] = (p => p.VelocidadeCritica, (p, v) => p.VelocidadeCritica = v),
            [nameof(ParametrosAnalise.JanelaAnaliseHoras)] = (p => p.JanelaAnaliseHoras, (p, v) => p.JanelaAnaliseHoras = v),
            [nameof(ParametrosAnalise.DiasAteCriticoAlerta)] = (p => p.DiasAteCriticoAlerta, (p, v) => p.DiasAteCriticoAlerta = v),
            [nameof(ParametrosAnalise.DeltaVizinhos)] = (p => p.DeltaVizinhos, (p, v) => p.DeltaVizinhos = v),
            [nameof(ParametrosAnalise.FaixaMinima)] = (p => p.FaixaMinima, (p, v) => p.FaixaMinima = v),
            [nameof(ParametrosAnalise.FaixaMaxima)] = (p => p.FaixaMaxima, (p, v) => p.FaixaMaxima = v),
            [nameof(ParametrosAnalise.SaltoMaximo)] = (p => p.SaltoMaximo, (p, v) => p.SaltoMaximo = v),
            [nameof(ParametrosAnalise.VariacaoMinimaParado)] = (p => p.VariacaoMinimaParado, (p, v) => p.VariacaoMinimaParado = v),
            [nameof(ParametrosAnalise.HorasSensorParado)] = (p => p.HorasSensorParado, (p, v) => p.HorasSensorParado = v),
            [nameof(ParametrosAnalise.IntervaloLeituraMinutos)] = (p => p.IntervaloLeituraMinutos, (p, v) => p.IntervaloLeituraMinutos = v),
            [nameof(ParametrosAnalise.IntervalosSemLeituraAvaria)] = (p => p.IntervalosSemLeituraAvaria, (p, v) => p.IntervalosSemLeituraAvaria = v),
            [nameof(ParametrosAnalise.DeltaTMinimoArejamento)] = (p => p.DeltaTMinimoArejamento, (p, v) => p.DeltaTMinimoArejamento = v),
            [nameof(ParametrosAnalise.HumidadeMaximaArejamento)] = (p => p.HumidadeMaximaArejamento, (p, v) => p.HumidadeMaximaArejamento = v),
        };

    public static IReadOnlyList<string> Chaves { get; } = Entradas.Keys.ToList();

    public static bool Existe(string chave) => Entradas.ContainsKey(chave);

    /// <summary>Converte "temperaturacritica" em "TemperaturaCritica"; lança erro se não existir.</summary>
    public static string NomeCanonico(string chave) =>
        Chaves.FirstOrDefault(k => string.Equals(k, chave, StringComparison.OrdinalIgnoreCase))
        ?? throw new DomainException($"Parâmetro desconhecido: '{chave}'. Consulte GET /api/parametros/chaves.");

    public static double Ler(ParametrosAnalise parametros, string chave) =>
        Entradas[NomeCanonico(chave)].Ler(parametros);

    public static void Aplicar(ParametrosAnalise parametros, string chave, double valor) =>
        Entradas[NomeCanonico(chave)].Escrever(parametros, valor);
}
