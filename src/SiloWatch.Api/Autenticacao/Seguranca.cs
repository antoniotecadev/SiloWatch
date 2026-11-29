using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SiloWatch.Application.Acesso;
using SiloWatch.Application.Utilizadores;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Api.Autenticacao;

/// <summary>
/// Políticas de autorização por perfil (RF-34, RNF-05). Em NestJS seriam Guards com @Roles(...).
///   Utilizador     qualquer pessoa autenticada (lê as unidades a que tem acesso)
///   Operacao       Operador, Gestor, Técnico, Administrador: tratar alertas
///   Gestao         Gestor, Técnico, Administrador: parâmetros por silo, reanalisar
///   Tecnico        Técnico, Administrador: gateways, conectores, silos novos, demonstração
///   Administracao  Administrador: clientes e utilizadores
/// O Director só lê. O acesso por unidade (RF-35) é verificado à parte, pelo filtro ComAcesso.
/// </summary>
public static class Politicas
{
    public const string Utilizador = "Utilizador";
    public const string Operacao = "Operacao";
    public const string Gestao = "Gestao";
    public const string Tecnico = "Tecnico";
    public const string Administracao = "Administracao";

    /// <summary>Nome da claim do perfil no token (e "role" para o ASP.NET Core).</summary>
    public const string ClaimPerfil = "perfil";

    public static void Registar(Microsoft.AspNetCore.Authorization.AuthorizationBuilder b)
    {
        b.AddPolicy(Utilizador, p => p.RequireAuthenticatedUser());
        b.AddPolicy(Operacao, p => p.RequireRole(Nomes(PerfilUtilizador.Operador, PerfilUtilizador.Gestor, PerfilUtilizador.Tecnico, PerfilUtilizador.Administrador)));
        b.AddPolicy(Gestao, p => p.RequireRole(Nomes(PerfilUtilizador.Gestor, PerfilUtilizador.Tecnico, PerfilUtilizador.Administrador)));
        b.AddPolicy(Tecnico, p => p.RequireRole(Nomes(PerfilUtilizador.Tecnico, PerfilUtilizador.Administrador)));
        b.AddPolicy(Administracao, p => p.RequireRole(Nomes(PerfilUtilizador.Administrador)));
    }

    private static string[] Nomes(params PerfilUtilizador[] perfis) => perfis.Select(p => p.ToString()).ToArray();
}

/// <summary>Secção "Jwt" do appsettings.json. A chave é um segredo: em produção vem de uma variável de ambiente.</summary>
public sealed class OpcoesJwt
{
    public const string Seccao = "Jwt";
    public string Chave { get; set; } = string.Empty;
    public string Emissor { get; set; } = "SiloWatch";
    public string Audiencia { get; set; } = "SiloWatch";
    public double ValidadeHoras { get; set; } = 8;

    public SymmetricSecurityKey ChaveAssinatura()
    {
        if (Encoding.UTF8.GetByteCount(Chave) < 32)
            throw new InvalidOperationException(
                "Falta Jwt:Chave (pelo menos 32 caracteres). Em docker-compose, defina SILOWATCH_JWT_CHAVE no .env.");
        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Chave));
    }
}

/// <summary>Cria o JWT devolvido no login. O Next.js (BFF) guarda-o num cookie httpOnly.</summary>
public sealed class GeradorTokens(Microsoft.Extensions.Options.IOptions<OpcoesJwt> opcoes, TimeProvider relogio)
{
    public SessaoResposta Criar(UtilizadorResposta u)
    {
        var o = opcoes.Value;
        var expira = relogio.GetUtcNow().AddHours(o.ValidadeHoras);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = o.Emissor,
            Audience = o.Audiencia,
            Expires = expira.UtcDateTime,
            SigningCredentials = new SigningCredentials(o.ChaveAssinatura(), SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, u.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Name, u.Nome),
                new Claim(JwtRegisteredClaimNames.Email, u.Email),
                new Claim(Politicas.ClaimPerfil, u.Perfil.ToString())
            ])
        });
        return new SessaoResposta(token, expira, u);
    }
}

/// <summary>
/// Quem faz o pedido, lido do token. Fora de um pedido HTTP (motor de análise em segundo plano) é o "sistema".
/// </summary>
public sealed class UtilizadorActualHttp(IHttpContextAccessor contexto) : IUtilizadorActual
{
    private ClaimsPrincipal? Principal => contexto.HttpContext?.User;

    public bool EhSistema => contexto.HttpContext is null;

    public Guid? Id => Guid.TryParse(Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) ? id : null;

    public string Nome => Principal?.FindFirstValue(JwtRegisteredClaimNames.Name) ?? "SiloWatch";

    public PerfilUtilizador? Perfil =>
        Enum.TryParse<PerfilUtilizador>(Principal?.FindFirstValue(Politicas.ClaimPerfil), out var p) ? p : null;
}

public static class FiltroAcesso
{
    /// <summary>
    /// Antes de executar o endpoint, verifica se o utilizador tem acesso à unidade do recurso indicado no
    /// parâmetro da rota (HU-12). Sem acesso → AcessoNegadoException → 403.
    /// </summary>
    public static RouteHandlerBuilder ComAcesso(this RouteHandlerBuilder endpoint, Recurso recurso, string parametroRota) =>
        endpoint.AddEndpointFilter(async (ctx, next) =>
        {
            var http = ctx.HttpContext;
            if (http.Request.RouteValues.TryGetValue(parametroRota, out var valor) && Guid.TryParse(valor?.ToString(), out var id))
                await http.RequestServices.GetRequiredService<ControloAcesso>().GarantirAsync(recurso, id, http.RequestAborted);
            return await next(ctx);
        });
}
