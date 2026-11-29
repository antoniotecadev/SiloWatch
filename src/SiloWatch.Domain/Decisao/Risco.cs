using SiloWatch.Domain.Analise;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Domain.Decisao;

/// <summary>
/// RN-07: risco em toneladas e kwanzas. É uma ESTIMATIVA: assume que cada sensor representa uma fatia igual
/// do grão. O ecrã diz isto ao utilizador.
///   Toneladas em risco = stock × (sensores em Atenção ou Crítico ÷ sensores válidos)
///   Valor em risco (Kz) = toneladas em risco × preço por tonelada (média pesada dos lotes activos)
/// </summary>
public static class Risco
{
    public static (decimal Toneladas, decimal ValorKz) EmRisco(decimal stockToneladas, int sensoresValidos, int sensoresComProblema, decimal precoMedioKz)
    {
        if (stockToneladas <= 0 || sensoresValidos <= 0 || sensoresComProblema <= 0)
            return (0, 0);

        var toneladas = Math.Round(stockToneladas * sensoresComProblema / sensoresValidos, 1);
        return (toneladas, Math.Round(toneladas * precoMedioKz, 0));
    }

    /// <summary>
    /// O problema principal de um silo, numa frase (para a ordem de escoamento e os ecrãs):
    /// o sensor pior (Crítico antes de Atenção; depois o que sobe mais depressa; depois o mais quente).
    /// Ex.: "ponto quente no cabo 2 (S3.C2.N4) a subir 0,8 °C/dia". Devolve null se não houver problema.
    /// </summary>
    public static string? ProblemaPrincipal(IEnumerable<ResultadoSensor> sensores)
    {
        var pior = sensores
            .Where(s => s.Estado is EstadoSensor.Atencao or EstadoSensor.Critico)
            .OrderByDescending(s => s.Estado == EstadoSensor.Critico)
            .ThenByDescending(s => s.VelocidadeGrausDia ?? double.MinValue)
            .ThenByDescending(s => s.Temperatura ?? double.MinValue)
            .FirstOrDefault();
        if (pior is null)
            return null;

        var regras = pior.Ocorrencias.Select(o => o.Regra).ToHashSet();
        if (regras.Contains(RegraAnalise.VelocidadeSubida) && pior.VelocidadeGrausDia is { } v)
            return $"ponto quente no cabo {pior.Cabo} ({pior.Endereco}) a subir {Formato.Numero(v)} °C/dia";
        if (regras.Contains(RegraAnalise.TemperaturaAbsoluta) && pior.Temperatura is { } t)
            return $"grão a {Formato.Graus(t)} no cabo {pior.Cabo} ({pior.Endereco})";
        if (pior.Temperatura is { } tv && pior.MediaVizinhos is { } m)
            return $"ponto quente localizado no cabo {pior.Cabo} ({pior.Endereco}), {Formato.Graus(tv - m)} acima dos vizinhos";
        return $"sensor {pior.Endereco} em {(pior.Estado == EstadoSensor.Critico ? "estado crítico" : "atenção")}";
    }
}
