using SiloWatch.Domain.Parametros;

namespace SiloWatch.Domain.Entidades;

public class ParametroSilo
{
    private ParametroSilo() { }

    internal ParametroSilo(Guid siloId, string chave, double valor)
    {
        SiloId = siloId;
        Chave = CatalogoParametros.NomeCanonico(chave);
        Valor = valor;
    }

    public Guid SiloId { get; private set; }
    public string Chave { get; private set; } = string.Empty;
    public double Valor { get; private set; }

    internal void AlterarValor(double valor) => Valor = valor;
}
