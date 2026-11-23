using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Parametros;

namespace SiloWatch.Domain.Entidades;

/// <summary>Milho, trigo, feijão... Cada tipo traz os seus parâmetros de análise por omissão (RF-04).</summary>
public class TipoGrao
{
    private TipoGrao() { }

    public TipoGrao(string nome, ParametrosAnalise? parametros = null)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("O nome do tipo de grão é obrigatório.");

        Id = Guid.NewGuid();
        Nome = nome.Trim();
        ActualizarParametros(parametros ?? new ParametrosAnalise());
    }

    public Guid Id { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public ParametrosAnalise Parametros { get; private set; } = new();

    public void ActualizarParametros(ParametrosAnalise parametros)
    {
        parametros.Validar();
        Parametros = parametros.Copiar();
    }
}
