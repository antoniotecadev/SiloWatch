namespace SiloWatch.Connectors;

/// <summary>
/// Contrato de todos os conectores. Não tem nenhum método de escrita:
/// o SiloWatch só lê da rede da fábrica (RNF-01).
/// </summary>
public interface IConectorLeitura
{
    Task<bool> TestarLigacaoAsync(CancellationToken ct);

    /// <summary>Lê o valor actual de cada endereço. Endereços sem resposta não aparecem no resultado.</summary>
    Task<IReadOnlyList<LeituraBruta>> LerAsync(IReadOnlyList<string> enderecos, CancellationToken ct);
}
