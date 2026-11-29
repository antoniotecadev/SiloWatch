namespace SiloWatch.Domain.Analise;

/// <summary>Uma leitura reduzida ao que o motor precisa: quando e quanto.</summary>
public readonly record struct PontoSerie(DateTimeOffset DataHora, double Valor);

/// <summary>
/// Velocidade de subida da temperatura (RN-02), em °C por dia.
///
/// É a inclinação da recta de regressão linear (mínimos quadrados) das leituras:
///   v = Σ (tᵢ − t̄)(Tᵢ − T̄) / Σ (tᵢ − t̄)²
/// Usar a recta em vez de "última menos primeira" evita que uma leitura com ruído dispare um falso alarme.
/// </summary>
public static class Regressao
{
    /// <summary>Devolve null se houver menos de 2 pontos ou se estiverem todos no mesmo instante.</summary>
    public static double? VelocidadeGrausDia(IReadOnlyList<PontoSerie> pontos)
    {
        if (pontos.Count < 2)
            return null;

        // O tempo é medido em dias a partir do primeiro ponto, para a inclinação sair em °C/dia
        // e para evitar números enormes (ticks) que perdem precisão.
        var origem = pontos[0].DataHora;
        double somaT = 0, somaV = 0;
        foreach (var p in pontos)
        {
            somaT += (p.DataHora - origem).TotalDays;
            somaV += p.Valor;
        }

        var mediaT = somaT / pontos.Count;
        var mediaV = somaV / pontos.Count;

        double numerador = 0, denominador = 0;
        foreach (var p in pontos)
        {
            var dt = (p.DataHora - origem).TotalDays - mediaT;
            numerador += dt * (p.Valor - mediaV);
            denominador += dt * dt;
        }

        return denominador == 0 ? null : numerador / denominador;
    }
}
