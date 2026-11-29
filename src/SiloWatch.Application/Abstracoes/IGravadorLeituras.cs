using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Abstracoes;

/// <summary>
/// Substitui um período inteiro de leituras de uma vez (dezenas de milhares de linhas).
/// Só é usado pela demonstração, para gerar o histórico que o gateway teria recolhido.
/// A implementação usa SqlBulkCopy (Infrastructure): com o EF Core seriam milhares de INSERT.
/// </summary>
public interface IGravadorLeituras
{
    Task SubstituirAsync(IReadOnlyCollection<Guid> sensores, DateTimeOffset desde, DateTimeOffset ate,
        IReadOnlyList<Leitura> leituras, CancellationToken ct);
}
