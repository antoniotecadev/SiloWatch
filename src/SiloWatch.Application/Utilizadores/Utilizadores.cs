using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Utilizadores;

// Pedidos
public sealed record LoginPedido(string Email, string PalavraPasse);

public sealed record CriarUtilizadorPedido(
    string Nome, string Email, PerfilUtilizador Perfil, string PalavraPasse, string? Telefone, IReadOnlyList<Guid>? Unidades);

public sealed record ActualizarUtilizadorPedido(
    string Nome, PerfilUtilizador Perfil, string? Telefone, bool Activo, IReadOnlyList<Guid>? Unidades);

public sealed record MudarPalavraPassePedido(string PalavraPasse);

// Respostas
public sealed record UnidadeAcesso(Guid Id, string Nome);

public sealed record UtilizadorResposta(
    Guid Id, string Nome, string Email, PerfilUtilizador Perfil, string? Telefone, bool Activo,
    bool VeTodasAsUnidades, IReadOnlyList<UnidadeAcesso> Unidades);

/// <summary>O que o login devolve (o token é para o BFF do Next.js guardar num cookie httpOnly).</summary>
public sealed record SessaoResposta(string Token, DateTimeOffset ExpiraEm, UtilizadorResposta Utilizador);

/// <summary>
/// Utilizadores e palavras-passe (RF-34, RNF-04). A implementação usa o ASP.NET Core Identity
/// (Infrastructure): a palavra-passe é guardada com hash PBKDF2 e há bloqueio após 5 tentativas falhadas.
/// Convenção: null = não existe (404); DomainException = regra falhou (400).
/// </summary>
public interface IGestaoUtilizadores
{
    /// <summary>Devolve o utilizador se o email e a palavra-passe estão certos e a conta está activa; senão null.</summary>
    Task<UtilizadorResposta?> VerificarCredenciaisAsync(string email, string palavraPasse, CancellationToken ct);

    Task<UtilizadorResposta?> ObterAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<UtilizadorResposta>> ListarAsync(CancellationToken ct);
    Task<UtilizadorResposta> CriarAsync(CriarUtilizadorPedido pedido, CancellationToken ct);
    Task<UtilizadorResposta?> ActualizarAsync(Guid id, ActualizarUtilizadorPedido pedido, CancellationToken ct);
    Task<bool> MudarPalavraPasseAsync(Guid id, string novaPalavraPasse, CancellationToken ct);
}
