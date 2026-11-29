using SiloWatch.Domain.Comum;

namespace SiloWatch.Domain.Entidades;

/// <summary>
/// Uma entrada de grão num silo (RF-12): quando, quanto, com que humidade e impurezas, de onde e a que preço.
/// O grão sai aos poucos (RF-13); cada saída fica registada num MovimentoLote. Faz parte do agregado Silo:
/// só se cria e altera através de Silo.RegistarEntrada e Silo.RegistarSaida.
/// </summary>
public class Lote
{
    public const double HumidadeMaxima = 40;

    private Lote() { }

    internal Lote(Guid siloId, DateTimeOffset dataEntrada, decimal toneladas, double humidade, double impurezas,
        string? origem, decimal precoToneladaKz)
    {
        if (toneladas <= 0)
            throw new DomainException("As toneladas do lote têm de ser maiores do que zero.");
        if (humidade is < 0 or > HumidadeMaxima)
            throw new DomainException($"A humidade à entrada tem de estar entre 0 e {HumidadeMaxima}%.");
        if (impurezas is < 0 or > 100)
            throw new DomainException("As impurezas têm de estar entre 0 e 100%.");
        if (precoToneladaKz < 0)
            throw new DomainException("O preço por tonelada não pode ser negativo.");
        if (origem?.Trim().Length > 200)
            throw new DomainException("A origem não pode ter mais de 200 caracteres.");

        Id = Guid.NewGuid();
        SiloId = siloId;
        DataEntrada = dataEntrada;
        ToneladasEntrada = toneladas;
        ToneladasActuais = toneladas;
        HumidadeEntrada = humidade;
        Impurezas = impurezas;
        Origem = string.IsNullOrWhiteSpace(origem) ? null : origem.Trim();
        PrecoToneladaKz = precoToneladaKz;
        Estado = EstadoLote.Activo;
    }

    public Guid Id { get; private set; }
    public Guid SiloId { get; private set; }
    public DateTimeOffset DataEntrada { get; private set; }
    public decimal ToneladasEntrada { get; private set; }
    public decimal ToneladasActuais { get; private set; }

    /// <summary>Humidade do grão à entrada (%). Grão mais húmido conserva-se pior (RN-08).</summary>
    public double HumidadeEntrada { get; private set; }
    public double Impurezas { get; private set; }
    public string? Origem { get; private set; }
    public decimal PrecoToneladaKz { get; private set; }
    public EstadoLote Estado { get; private set; }
    public List<MovimentoLote> Movimentos { get; private set; } = [];

    /// <summary>Tira até "toneladas" deste lote e devolve quanto tirou.</summary>
    internal decimal Retirar(decimal toneladas, string destino, DateTimeOffset quando)
    {
        var retirado = Math.Min(toneladas, ToneladasActuais);
        if (retirado <= 0)
            return 0;

        ToneladasActuais -= retirado;
        if (ToneladasActuais == 0)
            Estado = EstadoLote.Esgotado;
        Movimentos.Add(new MovimentoLote(Id, quando, retirado, destino));
        return retirado;
    }
}

/// <summary>Uma saída de grão de um lote (venda, moagem, transilagem...).</summary>
public class MovimentoLote
{
    private MovimentoLote() { }

    internal MovimentoLote(Guid loteId, DateTimeOffset dataHora, decimal toneladas, string destino)
    {
        Id = Guid.NewGuid();
        LoteId = loteId;
        DataHora = dataHora;
        Toneladas = toneladas;
        Destino = destino;
    }

    public Guid Id { get; private set; }
    public Guid LoteId { get; private set; }
    public DateTimeOffset DataHora { get; private set; }
    public decimal Toneladas { get; private set; }
    public string Destino { get; private set; } = string.Empty;
}
