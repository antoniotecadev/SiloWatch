namespace SiloWatch.Domain.Comum;

/// <summary>
/// Erro de regra de negócio (ex.: capacidade negativa). A API transforma-o numa resposta 400.
/// </summary>
public sealed class DomainException(string mensagem) : Exception(mensagem);
