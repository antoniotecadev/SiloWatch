using SiloWatch.Api.Autenticacao;
using SiloWatch.Application.Acesso;
using SiloWatch.Application.Decisao;
using SiloWatch.Application.Lotes;
using SiloWatch.Application.Meteorologia;

namespace SiloWatch.Api.Endpoints;

/// <summary>Semana 5: lotes e stock, meteorologia, arejamento e ordem de escoamento.</summary>
public static class DecisaoEndpoints
{
    public sealed record FonteMeteorologiaPedido(FonteMeteorologia Fonte);

    public static IEndpointRouteBuilder MapDecisao(this IEndpointRouteBuilder app)
    {
        // ---------- Lotes e stock (RF-12, RF-13, HU-07) ----------
        var lotes = app.MapGroup("/api/silos/{siloId:guid}").WithTags("Lotes e stock").RequireAuthorization(Politicas.Utilizador);

        lotes.MapGet("/lotes", async (Guid siloId, LotesService servico, CancellationToken ct) =>
                await servico.ObterAsync(siloId, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .ComAcesso(Recurso.Silo, "siloId")
            .WithSummary("Stock do silo (capacidade, livre, preço médio) e os seus lotes, com as saídas");

        lotes.MapPost("/lotes", async (Guid siloId, RegistarEntradaPedido pedido, LotesService servico, CancellationToken ct) =>
                await servico.RegistarEntradaAsync(siloId, pedido, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .RequireAuthorization(Politicas.Gestao)
            .ComAcesso(Recurso.Silo, "siloId")
            .WithSummary("Regista a entrada de um lote (não pode passar da capacidade livre)");

        lotes.MapPost("/saidas", async (Guid siloId, RegistarSaidaPedido pedido, LotesService servico, CancellationToken ct) =>
                await servico.RegistarSaidaAsync(siloId, pedido, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .RequireAuthorization(Politicas.Gestao)
            .ComAcesso(Recurso.Silo, "siloId")
            .WithSummary("Regista uma saída de grão (sai primeiro dos lotes mais antigos); igual ao stock = saída total");

        // ---------- Meteorologia e arejamento (RF-23 a RF-25, HU-04) ----------
        var decisao = app.MapGroup("/api").WithTags("Arejamento e escoamento").RequireAuthorization(Politicas.Utilizador);

        decisao.MapGet("/unidades/{unidadeId:guid}/meteorologia",
                async (Guid unidadeId, MeteorologiaService servico, CancellationToken ct) =>
                    await servico.ObterAsync(unidadeId, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .ComAcesso(Recurso.Unidade, "unidadeId")
            .WithSummary("Temperatura, humidade e chuva, agora e nas próximas 48 h (com a fonte)");

        decisao.MapGet("/unidades/{unidadeId:guid}/arejamento",
                async (Guid unidadeId, ArejamentoService servico, CancellationToken ct) =>
                    await servico.RecomendarUnidadeAsync(unidadeId, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .ComAcesso(Recurso.Unidade, "unidadeId")
            .WithSummary("Janelas de arejamento de cada silo nas próximas 48 h, com energia (kWh); maior risco primeiro");

        decisao.MapGet("/silos/{siloId:guid}/arejamento",
                async (Guid siloId, ArejamentoService servico, CancellationToken ct) =>
                    await servico.RecomendarSiloAsync(siloId, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .ComAcesso(Recurso.Silo, "siloId")
            .WithSummary("Janelas de arejamento de um silo");

        decisao.MapPost("/silos/{siloId:guid}/arejamento/decisoes",
                async (Guid siloId, DecidirArejamentoPedido pedido, ArejamentoService servico, IUtilizadorActual quem, CancellationToken ct) =>
                    await servico.DecidirAsync(siloId, pedido, quem.Nome, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .RequireAuthorization(Politicas.Operacao)
            .ComAcesso(Recurso.Silo, "siloId")
            .WithSummary("Aceita ou rejeita (com motivo) uma janela recomendada (RF-25)");

        decisao.MapPost("/silos/{siloId:guid}/arejamento/decisoes/{decisaoId:guid}/executada",
                async (Guid siloId, Guid decisaoId, ArejamentoService servico, IUtilizadorActual quem, CancellationToken ct) =>
                    await servico.MarcarExecutadaAsync(siloId, decisaoId, quem.Nome, ct) is { } r ? Results.Ok(r) : Results.NotFound())
            .RequireAuthorization(Politicas.Operacao)
            .ComAcesso(Recurso.Silo, "siloId")
            .WithSummary("Marca uma janela aceite como executada (os ventiladores foram ligados)");

        // ---------- Ordem de escoamento (RF-26, RF-27, HU-05) ----------
        decisao.MapGet("/escoamento",
                async (Guid? unidadeId, EscoamentoService servico, ControloAcesso acesso, CancellationToken ct) =>
                {
                    if (unidadeId is { } id)
                        await acesso.GarantirAsync(Recurso.Unidade, id, ct);
                    return Results.Ok(await servico.OrdemAsync(unidadeId, ct));
                })
            .WithSummary("Ordem de escoamento sugerida (RN-08), com a justificação e o valor em risco de cada silo");

        // ---------- Demonstração: fonte da meteorologia ----------
        var demo = app.MapGroup("/api/demo/meteorologia").WithTags("Demonstração").RequireAuthorization(Politicas.Utilizador);

        demo.MapGet("", (PreferenciaMeteorologia preferencia) => Results.Ok(new FonteMeteorologiaPedido(preferencia.Fonte)))
            .WithSummary("Fonte da meteorologia em uso: Real (Open-Meteo) ou Demonstracao");

        demo.MapPut("", (FonteMeteorologiaPedido pedido, PreferenciaMeteorologia preferencia) =>
            {
                preferencia.Fonte = pedido.Fonte;
                return Results.Ok(pedido);
            })
            .RequireAuthorization(Politicas.Tecnico)
            .WithSummary("Muda a fonte da meteorologia (a previsão de demonstração tem noites frescas e secas)");

        return app;
    }
}
