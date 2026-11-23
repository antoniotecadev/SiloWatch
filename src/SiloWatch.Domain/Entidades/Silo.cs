using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Parametros;

namespace SiloWatch.Domain.Entidades;

public class Silo
{
    public const int MaximoCabos = 12;
    public const int MaximoSensoresPorCabo = 15;

    private Silo() { }

    public Silo(Guid unidadeId, string codigo, decimal capacidadeToneladas, TipoSilo tipo,
        double alturaMetros, double potenciaVentiladoresKw, Guid tipoGraoId)
    {
        if (string.IsNullOrWhiteSpace(codigo) || codigo.Any(char.IsWhiteSpace))
            throw new DomainException("O código do silo é obrigatório e não pode ter espaços (ex.: S1).");
        if (codigo.Length > 50)
            throw new DomainException("O código do silo não pode ter mais de 50 caracteres.");
        if (capacidadeToneladas is <= 0 or > 100_000)
            throw new DomainException("A capacidade tem de estar entre 0 e 100 000 toneladas.");
        if (alturaMetros is <= 0 or > 80)
            throw new DomainException("A altura tem de estar entre 0 e 80 metros.");
        if (potenciaVentiladoresKw < 0)
            throw new DomainException("A potência dos ventiladores não pode ser negativa.");

        Id = Guid.NewGuid();
        UnidadeId = unidadeId;
        Codigo = codigo;
        CapacidadeToneladas = capacidadeToneladas;
        Tipo = tipo;
        AlturaMetros = alturaMetros;
        PotenciaVentiladoresKw = potenciaVentiladoresKw;
        TipoGraoId = tipoGraoId;
    }

    public Guid Id { get; private set; }
    public Guid UnidadeId { get; private set; }
    public Unidade? Unidade { get; private set; }
    public string Codigo { get; private set; } = string.Empty;
    public decimal CapacidadeToneladas { get; private set; }
    public TipoSilo Tipo { get; private set; }
    public double AlturaMetros { get; private set; }
    public double PotenciaVentiladoresKw { get; private set; }
    public Guid TipoGraoId { get; private set; }
    public TipoGrao? TipoGrao { get; private set; }
    public List<Cabo> Cabos { get; private set; } = [];

    /// <summary>Sobreposições de parâmetros só para este silo (RF-05).</summary>
    public List<ParametroSilo> Parametros { get; private set; } = [];

    public int TotalSensores => Cabos.Sum(c => c.Sensores.Count);

    /// <summary>
    /// RF-03: cria os cabos e os sensores de uma vez. O nível 1 é o mais perto do fundo;
    /// os sensores ficam distribuídos de forma igual ao longo da altura.
    /// </summary>
    public void GerarCabosESensores(int numeroCabos, int sensoresPorCabo)
    {
        if (Cabos.Count > 0)
            throw new DomainException("Este silo já tem cabos configurados.");
        if (numeroCabos is < 1 or > MaximoCabos)
            throw new DomainException($"O número de cabos tem de estar entre 1 e {MaximoCabos}.");
        if (sensoresPorCabo is < 1 or > MaximoSensoresPorCabo)
            throw new DomainException($"O número de sensores por cabo tem de estar entre 1 e {MaximoSensoresPorCabo}.");

        for (var numero = 1; numero <= numeroCabos; numero++)
        {
            var (x, y) = PosicaoCabo(numero, numeroCabos);
            var cabo = new Cabo(Id, numero, x, y);

            for (var nivel = 1; nivel <= sensoresPorCabo; nivel++)
            {
                var altura = Math.Round(AlturaMetros * nivel / (sensoresPorCabo + 1), 2);
                cabo.AdicionarSensor(nivel, altura, $"{Codigo}.C{numero}.N{nivel}");
            }

            Cabos.Add(cabo);
        }
    }

    /// <summary>
    /// Posição do cabo vista de cima, num círculo de raio 1 (0,0 = centro do silo).
    /// Um só cabo fica no centro; vários ficam num anel a 60% do raio.
    /// </summary>
    public static (double X, double Y) PosicaoCabo(int numero, int total)
    {
        if (total == 1) return (0, 0);
        var angulo = 2 * Math.PI * (numero - 1) / total;
        return (Math.Round(0.6 * Math.Cos(angulo), 3), Math.Round(0.6 * Math.Sin(angulo), 3));
    }

    /// <summary>RF-05: sobrepõe um parâmetro do tipo de grão, mas só se o conjunto final continuar válido.</summary>
    public void DefinirParametro(string chave, double valor, ParametrosAnalise parametrosDoTipoGrao)
    {
        var nome = CatalogoParametros.NomeCanonico(chave);

        var candidatos = Parametros
            .Where(p => p.Chave != nome)
            .Select(p => (p.Chave, p.Valor))
            .Append((nome, valor));
        parametrosDoTipoGrao.ComSobreposicoes(candidatos); // lança DomainException se ficar inválido

        var existente = Parametros.FirstOrDefault(p => p.Chave == nome);
        if (existente is null)
            Parametros.Add(new ParametroSilo(Id, nome, valor));
        else
            existente.AlterarValor(valor);
    }

    public void RemoverParametro(string chave)
    {
        var nome = CatalogoParametros.NomeCanonico(chave);
        var existente = Parametros.FirstOrDefault(p => p.Chave == nome);
        if (existente is not null) Parametros.Remove(existente);
    }

    public ParametrosAnalise ParametrosEfectivos(ParametrosAnalise parametrosDoTipoGrao) =>
        parametrosDoTipoGrao.ComSobreposicoes(Parametros.Select(p => (p.Chave, p.Valor)));
}
