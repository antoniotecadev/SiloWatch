using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using SiloWatch.Application.Gateways;
using SiloWatch.Contracts;

namespace SiloWatch.Api.Autenticacao;

/// <summary>
/// Autenticação dos gateways pela chave no cabeçalho X-Api-Key (RNF-05).
///
/// Em NestJS isto seria uma "Passport strategy" (HeaderAPIKeyStrategy) usada por um Guard.
/// Em ASP.NET Core é um "authentication handler": corre antes do endpoint, lê o cabeçalho e, se a chave
/// for válida, cria um utilizador (ClaimsPrincipal) com o Id do gateway. O endpoint lê esse Id com
/// <see cref="ObterGatewayId"/> e nunca confia num Id enviado no corpo do pedido.
/// </summary>
public sealed class AutenticacaoGatewayHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> opcoes,
    ILoggerFactory logger,
    UrlEncoder codificador,
    GatewayService gateways)
    : AuthenticationHandler<AuthenticationSchemeOptions>(opcoes, logger, codificador)
{
    public const string Esquema = "ChaveGateway";
    public const string Politica = "Gateway";
    public const string ClaimGatewayId = "gateway_id";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(ApiGateway.CabecalhoChave, out var valores) || string.IsNullOrWhiteSpace(valores))
            return AuthenticateResult.NoResult(); // sem cabeçalho: a autorização responde 401

        var gatewayId = await gateways.AutenticarAsync(valores.ToString(), Context.RequestAborted);
        if (gatewayId is null)
        {
            Logger.LogWarning("Pedido de gateway com chave inválida ou gateway desactivado, de {Ip}",
                Context.Connection.RemoteIpAddress);
            return AuthenticateResult.Fail("Chave de gateway inválida ou gateway desactivado.");
        }

        var identidade = new ClaimsIdentity([new Claim(ClaimGatewayId, gatewayId.Value.ToString())], Esquema);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identidade), Esquema));
    }

    /// <summary>Id do gateway autenticado neste pedido.</summary>
    public static Guid ObterGatewayId(ClaimsPrincipal utilizador) =>
        Guid.Parse(utilizador.FindFirstValue(ClaimGatewayId)
            ?? throw new InvalidOperationException("Pedido sem gateway autenticado."));
}
