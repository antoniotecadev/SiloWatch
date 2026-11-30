using SiloWatch.Api.Autenticacao;
using SiloWatch.Application.Acesso;
using SiloWatch.Application.Relatorios;

namespace SiloWatch.Api.Endpoints;

/// <summary>Semana 6: relatório semanal de um silo em PDF (RF-32).</summary>
public static class RelatoriosEndpoints
{
    public static IEndpointRouteBuilder MapRelatorios(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/silos/{siloId:guid}/relatorio",
                async (Guid siloId, DateOnly? semana, RelatorioService servico, IGeradorRelatorioPdf gerador, CancellationToken ct) =>
                {
                    if (await servico.GerarAsync(siloId, semana, ct) is not { } relatorio)
                        return Results.NotFound();

                    var nome = $"SiloWatch-{relatorio.Silo}-{relatorio.Desde.ToOffset(TimeSpan.FromHours(1)):yyyy-MM-dd}.pdf";
                    return Results.File(gerador.Gerar(relatorio), "application/pdf", nome);
                })
            .WithTags("Relatórios")
            .RequireAuthorization(Politicas.Utilizador)
            .ComAcesso(Recurso.Silo, "siloId")
            .WithSummary("Relatório semanal do silo em PDF: resumo, temperatura, alertas, acções, arejamento, stock e risco")
            .WithDescription("Sem 'semana': os últimos 7 dias. Com 'semana' (ex.: 2026-11-23): a semana, de segunda a domingo, que contém essa data.");

        return app;
    }
}
