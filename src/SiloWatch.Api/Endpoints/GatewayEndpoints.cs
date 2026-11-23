using System.Security.Claims;
using SiloWatch.Api.Autenticacao;
using SiloWatch.Application.Gateways;
using SiloWatch.Application.Ingestao;
using SiloWatch.Contracts;

namespace SiloWatch.Api.Endpoints;

/// <summary>
/// Endpoints chamados PELO gateway (não por pessoas). Todos exigem a chave no cabeçalho X-Api-Key.
/// O gateway é sempre quem inicia a ligação (RNF-02): a API nunca chama o gateway.
/// </summary>
public static class GatewayEndpoints
{
    public static IEndpointRouteBuilder MapGatewayIngestao(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("")
            .WithTags("Gateway (ingestão)")
            .RequireAuthorization(AutenticacaoGatewayHandler.Politica);

        // O gateway pede a sua configuração: conectores activos e mapeamentos.
        grupo.MapGet(ApiGateway.RotaConfiguracao,
            async (ClaimsPrincipal utilizador, GatewayService servico, CancellationToken ct) =>
                await servico.ObterConfiguracaoAsync(AutenticacaoGatewayHandler.ObterGatewayId(utilizador), ct) is { } configuracao
                    ? Results.Ok(configuracao)
                    : Results.NotFound())
            .WithSummary("Configuração do gateway autenticado");

        // RF-09: o gateway envia um lote de leituras. Um lote vazio serve de sinal de vida.
        grupo.MapPost(ApiGateway.RotaLeituras,
            async (LoteLeituras lote, ClaimsPrincipal utilizador, IngestaoService servico, CancellationToken ct) =>
                Results.Ok(await servico.ReceberAsync(AutenticacaoGatewayHandler.ObterGatewayId(utilizador), lote, ct)))
            .WithSummary("Recebe um lote de leituras (idempotente)");

        return app;
    }
}
