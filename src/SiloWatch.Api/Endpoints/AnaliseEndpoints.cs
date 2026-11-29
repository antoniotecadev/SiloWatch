using SiloWatch.Application.Acesso;
using SiloWatch.Api.Autenticacao;
using SiloWatch.Application.Alertas;
using SiloWatch.Application.Analise;
using SiloWatch.Application.Demonstracao;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Api.Endpoints;

/// <summary>Semana 3: motor de análise (RF-14 a RF-17), alertas (RF-18 a RF-20) e ferramentas da demonstração.</summary>
public static class AnaliseEndpoints
{
    public static IEndpointRouteBuilder MapAnalise(this IEndpointRouteBuilder app)
    {
        // ---------- Análise ----------
        var analise = app.MapGroup("/api").WithTags("Análise").RequireAuthorization(Politicas.Utilizador);

        analise.MapGet("/silos/{siloId:guid}/analise",
            async (Guid siloId, AnaliseService servico, CancellationToken ct) =>
                await servico.ObterAnaliseAsync(siloId, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .ComAcesso(Recurso.Silo, "siloId")
            .WithSummary("Último resultado do motor: índice de risco, estado e detalhe de cada sensor");

        analise.MapPost("/silos/{siloId:guid}/analise",
            async (Guid siloId, AnaliseService servico, CancellationToken ct) =>
                await servico.AnalisarSiloAsync(siloId, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .RequireAuthorization(Politicas.Gestao)
            .ComAcesso(Recurso.Silo, "siloId")
            .WithSummary("Analisa o silo agora (normalmente corre sozinho a cada lote e de hora a hora)");

        analise.MapGet("/unidades/{unidadeId:guid}/analise",
            async (Guid unidadeId, AnaliseService servico, CancellationToken ct) =>
                await servico.ResumoUnidadeAsync(unidadeId, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .ComAcesso(Recurso.Unidade, "unidadeId")
            .WithSummary("Estado e índice de risco de cada silo da unidade");

        // ---------- Alertas ----------
        var alertas = app.MapGroup("/api/alertas").WithTags("Alertas").RequireAuthorization(Politicas.Utilizador);

        alertas.MapGet("",
            async (FiltroEstadoAlerta? estado, Guid? unidadeId, Guid? siloId, CategoriaAlerta? categoria, int? limite,
                    AlertasService servico, CancellationToken ct) =>
                Results.Ok(await servico.ListarAsync(estado, unidadeId, siloId, categoria, limite, ct)))
            .WithSummary("Lista de alertas das unidades a que tem acesso (por omissão, só os abertos), os mais graves primeiro");

        alertas.MapGet("/{alertaId:guid}",
            async (Guid alertaId, AlertasService servico, CancellationToken ct) =>
                await servico.ObterAsync(alertaId, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .ComAcesso(Recurso.Alerta, "alertaId")
            .WithSummary("Detalhe de um alerta, com as notificações enviadas");

        alertas.MapPost("/{alertaId:guid}/reconhecer",
            async (Guid alertaId, AlertasService servico, IUtilizadorActual quem, CancellationToken ct) =>
                await servico.ReconhecerAsync(alertaId, quem.Nome, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .RequireAuthorization(Politicas.Operacao)
            .ComAcesso(Recurso.Alerta, "alertaId")
            .WithSummary("Novo → Reconhecido (regista quem, a partir do token, e quando)");

        alertas.MapPost("/{alertaId:guid}/tratamento",
            async (Guid alertaId, AlertasService servico, IUtilizadorActual quem, CancellationToken ct) =>
                await servico.IniciarTratamentoAsync(alertaId, quem.Nome, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .RequireAuthorization(Politicas.Operacao)
            .ComAcesso(Recurso.Alerta, "alertaId")
            .WithSummary("→ Em tratamento");

        alertas.MapPost("/{alertaId:guid}/resolver",
            async (Guid alertaId, ResolverAlertaPedido pedido, AlertasService servico, IUtilizadorActual quem, CancellationToken ct) =>
                await servico.ResolverAsync(alertaId, pedido, quem.Nome, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .RequireAuthorization(Politicas.Operacao)
            .ComAcesso(Recurso.Alerta, "alertaId")
            .WithSummary("→ Resolvido, com a acção feita (arejamento, transilagem, escoamento, inspecção)");

        // ---------- Demonstração ----------
        var demo = app.MapGroup("/api/demo").WithTags("Demonstração").RequireAuthorization(Politicas.Tecnico);

        demo.MapPost("/silos/{siloId:guid}/cenario",
            async (Guid siloId, CenarioDemoPedido? pedido, DemonstracaoService servico, CancellationToken ct) =>
                await servico.ActivarCenarioAsync(siloId, pedido ?? new CenarioDemoPedido(), ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .WithSummary("Encena um problema no silo (ponto quente, avaria, migração de humidade) já com o histórico de dias")
            .WithDescription(
                "Põe o cenário no conector Simulador com início no passado e gera o histórico que o gateway teria " +
                "recolhido. A análise corre logo: o alerta e o email aparecem em segundos. " +
                "Corpo vazio = ponto quente no cabo 2, a meio, a 0,8 °C/dia, há 6 dias (crítico previsto em ~4 dias). " +
                "Para ver o alerta passar a Crítico, repita com diasDesdeInicio = 8.");

        demo.MapDelete("/silos/{siloId:guid}/cenario",
            async (Guid siloId, DemonstracaoService servico, IServiceScopeFactory scopes, IHostApplicationLifetime vida,
                IConfiguration configuracao, ILoggerFactory logs, CancellationToken ct) =>
            {
                if (await servico.ReporAsync(siloId, ct) is not { } r)
                    return Results.NotFound();

                // Segunda passagem uns segundos depois, quando o gateway já tem a configuração nova
                // (ver DemonstracaoService.ConfirmarReposicaoAsync). Corre em segundo plano.
                var esperada = await servico.ConfiguracaoDoSimuladorAsync(siloId, ct);
                var espera = TimeSpan.FromSeconds(configuracao.GetValue("Demo:SegundosConfirmacaoReposicao", 45));
                if (esperada is not null && espera > TimeSpan.Zero)
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            await Task.Delay(espera, vida.ApplicationStopping);
                            await using var scope = scopes.CreateAsyncScope();
                            await scope.ServiceProvider.GetRequiredService<DemonstracaoService>()
                                .ConfirmarReposicaoAsync(siloId, esperada, vida.ApplicationStopping);
                        }
                        catch (OperationCanceledException) { }
                        catch (Exception ex)
                        {
                            logs.CreateLogger("Demonstracao").LogWarning(ex, "A confirmação da reposição do silo {Silo} falhou.", siloId);
                        }
                    });
                return Results.Ok(r);
            })
            .WithSummary("Repõe o silo saudável: tira os cenários, regenera o histórico e resolve os alertas abertos");

        return app;
    }
}
