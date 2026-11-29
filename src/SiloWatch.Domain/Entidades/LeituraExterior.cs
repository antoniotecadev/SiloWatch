namespace SiloWatch.Domain.Entidades;

/// <summary>
/// Meteorologia de uma unidade numa hora (RF-23): temperatura, humidade relativa e chuva, observadas ou
/// previstas. Guardada na base de dados como cache: se o serviço de meteorologia falhar, usa-se a última
/// previsão (risco "API de meteorologia indisponível na demo", secção 11). Chave: (UnidadeId, DataHora).
/// </summary>
public class LeituraExterior
{
    private LeituraExterior() { }

    public LeituraExterior(Guid unidadeId, DateTimeOffset dataHora, double temperatura, double humidadeRelativa,
        double precipitacaoMm, int? probabilidadeChuva, bool ePrevisao, string fonte, DateTimeOffset obtidaEm)
    {
        UnidadeId = unidadeId;
        DataHora = new DateTimeOffset(dataHora.UtcTicks - dataHora.UtcTicks % TimeSpan.TicksPerHour, TimeSpan.Zero);
        Actualizar(temperatura, humidadeRelativa, precipitacaoMm, probabilidadeChuva, ePrevisao, fonte, obtidaEm);
    }

    public Guid UnidadeId { get; private set; }

    /// <summary>Início da hora, em UTC.</summary>
    public DateTimeOffset DataHora { get; private set; }
    public double Temperatura { get; private set; }
    public double HumidadeRelativa { get; private set; }
    public double PrecipitacaoMm { get; private set; }
    public int? ProbabilidadeChuva { get; private set; }
    public bool EPrevisao { get; private set; }

    /// <summary>"Open-Meteo" ou "Demonstração".</summary>
    public string Fonte { get; private set; } = string.Empty;
    public DateTimeOffset ObtidaEm { get; private set; }

    public void Actualizar(double temperatura, double humidadeRelativa, double precipitacaoMm, int? probabilidadeChuva,
        bool ePrevisao, string fonte, DateTimeOffset obtidaEm)
    {
        Temperatura = Math.Round(temperatura, 1);
        HumidadeRelativa = Math.Clamp(Math.Round(humidadeRelativa, 0), 0, 100);
        PrecipitacaoMm = Math.Max(0, Math.Round(precipitacaoMm, 1));
        ProbabilidadeChuva = probabilidadeChuva is { } p ? Math.Clamp(p, 0, 100) : null;
        EPrevisao = ePrevisao;
        Fonte = fonte;
        ObtidaEm = obtidaEm;
    }
}
