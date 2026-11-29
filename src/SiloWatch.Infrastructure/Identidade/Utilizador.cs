using Microsoft.AspNetCore.Identity;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Infrastructure.Identidade;

/// <summary>
/// Utilizador do ASP.NET Core Identity (RF-34, RNF-04): email, hash da palavra-passe (PBKDF2), bloqueio
/// após tentativas falhadas... tudo herdado de IdentityUser. Acrescentamos o nome, o perfil e se está activo.
/// Fica na Infrastructure porque depende do Identity; o domínio só conhece o Id e o PerfilUtilizador.
/// </summary>
public sealed class Utilizador : IdentityUser<Guid>
{
    public string Nome { get; set; } = string.Empty;
    public PerfilUtilizador Perfil { get; set; }
    public bool Activo { get; set; } = true;
    public DateTimeOffset CriadoEm { get; set; }
}
