using SiloWatch.Domain.Comum;

namespace SiloWatch.Domain.Entidades;

/// <summary>
/// Um valor medido por um sensor num instante. É a tabela que mais cresce
/// (50 silos × 100 sensores × 6 leituras por hora ≈ 720 000 linhas por dia no limite do RNF-08).
/// A chave primária é (SensorId, DataHora): é isto que torna o envio idempotente (RNF-07).
/// </summary>
public class Leitura
{
    private Leitura() { }

    public Leitura(Guid sensorId, DateTimeOffset dataHora, double valor, QualidadeLeitura qualidade)
    {
        // Valores estranhos (ex.: 127 °C) são aceites de propósito: detectar o sensor avariado
        // é trabalho do motor de análise (RN-04). Aqui só recusamos o que nem é um número.
        if (!double.IsFinite(valor))
            throw new DomainException("O valor da leitura tem de ser um número finito.");

        SensorId = sensorId;
        DataHora = NormalizarDataHora(dataHora);
        Valor = valor;
        Qualidade = qualidade;
    }

    public Guid SensorId { get; private set; }

    /// <summary>Sempre em UTC e ao segundo (ver NormalizarDataHora).</summary>
    public DateTimeOffset DataHora { get; private set; }
    public double Valor { get; private set; }
    public QualidadeLeitura Qualidade { get; private set; }

    /// <summary>
    /// Converte para UTC e corta as fracções de segundo. A base de dados guarda a hora ao segundo;
    /// se não cortássemos aqui, "12:00:00.300" e "12:00:00.000" seriam diferentes em memória mas
    /// iguais na base de dados, e a detecção de duplicados falharia.
    /// </summary>
    public static DateTimeOffset NormalizarDataHora(DateTimeOffset dataHora)
    {
        var utc = dataHora.ToUniversalTime();
        return new DateTimeOffset(utc.Ticks - utc.Ticks % TimeSpan.TicksPerSecond, TimeSpan.Zero);
    }
}
