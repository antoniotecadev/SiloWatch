using SiloWatch.Domain.Comum;

namespace SiloWatch.Domain.Parametros;

/// <summary>
/// Limites usados pelo motor de análise (secção 5 do documento de requisitos).
/// Os valores por omissão são ILUSTRATIVOS e devem ser validados com a TECNIMIL.
/// </summary>
public class ParametrosAnalise
{
    // RN-01: limite absoluto (°C)
    public double TemperaturaAtencao { get; set; } = 28;
    public double TemperaturaCritica { get; set; } = 32;

    // RN-02: velocidade de subida (°C por dia)
    public double VelocidadeAtencao { get; set; } = 0.5;
    public double VelocidadeCritica { get; set; } = 1.0;
    public double JanelaAnaliseHoras { get; set; } = 72;
    public double DiasAteCriticoAlerta { get; set; } = 3;

    // RN-03: comparação com vizinhos (°C)
    public double DeltaVizinhos { get; set; } = 4;

    // RN-04: sensor avariado
    public double FaixaMinima { get; set; } = -10;
    public double FaixaMaxima { get; set; } = 70;
    public double SaltoMaximo { get; set; } = 8;
    public double VariacaoMinimaParado { get; set; } = 0.05;
    public double HorasSensorParado { get; set; } = 48;
    public double IntervaloLeituraMinutos { get; set; } = 10;
    public double IntervalosSemLeituraAvaria { get; set; } = 3;

    // RN-06: arejamento
    public double DeltaTMinimoArejamento { get; set; } = 5;
    public double HumidadeMaximaArejamento { get; set; } = 75;

    public void Validar()
    {
        if (TemperaturaCritica <= TemperaturaAtencao)
            throw new DomainException("A temperatura crítica tem de ser maior do que a temperatura de atenção.");
        if (VelocidadeAtencao <= 0 || VelocidadeCritica <= VelocidadeAtencao)
            throw new DomainException("As velocidades têm de ser positivas e a crítica maior do que a de atenção.");
        if (JanelaAnaliseHoras is < 6 or > 720)
            throw new DomainException("A janela de análise tem de estar entre 6 e 720 horas.");
        if (DiasAteCriticoAlerta <= 0)
            throw new DomainException("Os dias até ao crítico para alerta têm de ser positivos.");
        if (DeltaVizinhos <= 0)
            throw new DomainException("A diferença para os vizinhos tem de ser positiva.");
        if (FaixaMinima >= FaixaMaxima)
            throw new DomainException("A faixa mínima do sensor tem de ser menor do que a máxima.");
        if (TemperaturaCritica >= FaixaMaxima || TemperaturaAtencao <= FaixaMinima)
            throw new DomainException("Os limites de temperatura têm de ficar dentro da faixa física do sensor.");
        if (SaltoMaximo <= 0 || VariacaoMinimaParado < 0 || HorasSensorParado < 1)
            throw new DomainException("Os parâmetros de detecção de avaria são inválidos.");
        if (IntervaloLeituraMinutos is < 1 or > 1440 || IntervalosSemLeituraAvaria < 1)
            throw new DomainException("O intervalo entre leituras tem de estar entre 1 e 1440 minutos.");
        if (DeltaTMinimoArejamento <= 0)
            throw new DomainException("A diferença mínima de temperatura para arejar tem de ser positiva.");
        if (HumidadeMaximaArejamento is <= 0 or > 100)
            throw new DomainException("A humidade máxima para arejar tem de estar entre 0 e 100%.");
    }

    public ParametrosAnalise Copiar() => (ParametrosAnalise)MemberwiseClone();

    /// <summary>Devolve uma cópia com as sobreposições aplicadas; o original não muda.</summary>
    public ParametrosAnalise ComSobreposicoes(IEnumerable<(string Chave, double Valor)> sobreposicoes)
    {
        var copia = Copiar();
        foreach (var (chave, valor) in sobreposicoes)
            CatalogoParametros.Aplicar(copia, chave, valor);
        copia.Validar();
        return copia;
    }
}
