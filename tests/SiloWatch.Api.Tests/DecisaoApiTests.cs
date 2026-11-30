using System.Net;
using System.Net.Http.Json;
using SiloWatch.Contracts;

namespace SiloWatch.Api.Tests;

/// <summary>Semana 5 de ponta a ponta: lotes e stock, risco em kwanzas, ordem de escoamento e arejamento.</summary>
[Collection(ColeccaoApi.Nome)]
public sealed class DecisaoApiTests(ApiFabrica api)
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = ApiGateway.OpcoesJson;

    public sealed record LoteItem(decimal ToneladasEntrada, decimal ToneladasActuais, string Estado);
    public sealed record StockItem(decimal CapacidadeToneladas, decimal StockToneladas, decimal CapacidadeLivreToneladas,
        decimal PrecoMedioToneladaKz, List<LoteItem> Lotes);
    public sealed record AnaliseRiscoItem(string Estado, decimal StockToneladas, decimal ToneladasRisco, decimal ValorRiscoKz, string? Problema,
        int SensoresValidos, int SensoresAtencao, int SensoresCriticos);
    public sealed record EscoamentoItem(int Posicao, string Codigo, decimal StockToneladas, string Criterio, string Justificacao, decimal ValorRiscoKz);
    public sealed record JanelaItem(DateTimeOffset Inicio, DateTimeOffset Fim, int Horas, double EnergiaKWh);
    public sealed record ArejamentoSiloItem(string Codigo, int IndiceRisco, double? TemperaturaGrao, JanelaItem? Recomendada, string Explicacao);
    public sealed record ArejamentoItem(string Fonte, List<object> Previsao, List<ArejamentoSiloItem> Silos);
    public sealed record DecisaoItem(Guid Id, string Estado, string RegistadaPor, string? ExecutadaPor);
    public sealed record PainelUnidadeItem(string Nome, decimal StockToneladas, decimal ValorRiscoKz);
    public sealed record PainelItem(List<PainelUnidadeItem> Unidades, decimal ValorRiscoKz);

    private async Task<Guid> SiloAsync(string codigo)
    {
        var (benguela, _) = await api.UnidadesAsync();
        var silos = await api.Cliente().GetFromJsonAsync<List<ApiFabrica.SiloItem>>($"/api/unidades/{benguela}/silos", Json);
        return silos!.Single(s => s.Codigo == codigo).Id;
    }

    [Fact]
    public async Task HU07_entrada_acima_da_capacidade_livre_e_recusada_e_a_saida_actualiza_o_stock()
    {
        var s4 = await SiloAsync("S4");
        var gestor = api.Cliente(ApiFabrica.Gestor);

        var antes = await gestor.GetFromJsonAsync<StockItem>($"/api/silos/{s4}/lotes", Json);
        Assert.Equal(450, antes!.StockToneladas);
        Assert.Equal(550, antes.CapacidadeLivreToneladas);

        var demais = await gestor.PostAsJsonAsync($"/api/silos/{s4}/lotes",
            new { toneladas = 600, humidadeEntrada = 13, impurezas = 1, origem = "Teste", precoToneladaKz = 280000 }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, demais.StatusCode);
        Assert.Contains("550 t livres", await demais.Content.ReadAsStringAsync());

        var entrada = await gestor.PostAsJsonAsync($"/api/silos/{s4}/lotes",
            new { toneladas = 100, humidadeEntrada = 14, impurezas = 1, origem = "Teste", precoToneladaKz = 300000 }, Json);
        Assert.Equal(550, (await entrada.Content.ReadFromJsonAsync<StockItem>(Json))!.StockToneladas);

        // Saída de 150 t: sai primeiro do lote mais antigo (os 450 t de há 75 dias).
        var saida = await gestor.PostAsJsonAsync($"/api/silos/{s4}/saidas", new { toneladas = 150, destino = "Moagem" }, Json);
        var depois = await saida.Content.ReadFromJsonAsync<StockItem>(Json);
        Assert.Equal(400, depois!.StockToneladas);
        Assert.Contains(depois.Lotes, l => l.ToneladasEntrada == 450 && l.ToneladasActuais == 300);
        Assert.Contains(depois.Lotes, l => l.ToneladasEntrada == 100 && l.ToneladasActuais == 100);

        // Repor os 450 t originais para não afectar outros testes.
        await gestor.PostAsJsonAsync($"/api/silos/{s4}/saidas", new { toneladas = 100, destino = "Teste" }, Json);
        await gestor.PostAsJsonAsync($"/api/silos/{s4}/lotes",
            new { toneladas = 150, humidadeEntrada = 12.8, impurezas = 0.8, origem = "Teste", precoToneladaKz = 260000 }, Json);

        // O Operador e o Director não registam lotes.
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Cliente(ApiFabrica.Operador).PostAsJsonAsync($"/api/silos/{s4}/saidas",
            new { toneladas = 1, destino = "X" }, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Cliente(ApiFabrica.Director).PostAsJsonAsync($"/api/silos/{s4}/lotes",
            new { toneladas = 1, humidadeEntrada = 13, impurezas = 1, precoToneladaKz = 1 }, Json)).StatusCode);
    }

    [Fact]
    public async Task RN07_RN08_ponto_quente_poe_toneladas_e_kwanzas_em_risco_e_o_silo_primeiro_na_ordem_de_escoamento()
    {
        var s2 = await SiloAsync("S2");
        var (benguela, _) = await api.UnidadesAsync();
        var admin = api.Cliente();
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"/api/demo/silos/{s2}/cenario", new { tipo = "PontoQuente" }, Json)).StatusCode);

        try
        {
            // S2: 600 t a 275 000 Kz/t. RN-07: toneladas = 600 × sensores com problema ÷ 48 válidos.
            // (1 sensor → 12,5 t → 3 437 500 Kz; um vizinho também em atenção → 25 t.)
            var analise = await admin.GetFromJsonAsync<AnaliseRiscoItem>($"/api/silos/{s2}/analise", Json);
            var comProblema = analise!.SensoresAtencao + analise.SensoresCriticos;
            Assert.InRange(comProblema, 1, 5);
            var toneladas = Math.Round(600m * comProblema / analise.SensoresValidos, 1);
            var valor = Math.Round(toneladas * 275_000m, 0);
            Assert.Equal(600, analise.StockToneladas);
            Assert.Equal(toneladas, analise.ToneladasRisco);
            Assert.Equal(valor, analise.ValorRiscoKz);
            Assert.StartsWith("ponto quente no cabo 2 (S2.C2.N4) a subir", analise.Problema);

            // HU-01: o total da unidade é a soma dos silos.
            var painel = await api.Cliente(ApiFabrica.Gestor).GetFromJsonAsync<PainelItem>("/api/painel", Json);
            Assert.Equal(valor, painel!.Unidades.Single(u => u.Nome == "Moagem de Benguela").ValorRiscoKz);
            Assert.True(painel.ValorRiscoKz >= valor);

            // HU-05: o S2 sai primeiro, com a justificação em português.
            var ordem = await api.Cliente(ApiFabrica.Director).GetFromJsonAsync<List<EscoamentoItem>>($"/api/escoamento?unidadeId={benguela}", Json);
            Assert.Equal("S2", ordem![0].Codigo);
            Assert.Equal("Risco", ordem[0].Criterio);
            Assert.StartsWith("Silo S2 primeiro: ponto quente no cabo 2 (S2.C2.N4) a subir", ordem[0].Justificacao);
            Assert.Contains("crítico previsto em", ordem[0].Justificacao);
            Assert.Contains(SiloWatch.Domain.Comum.Formato.Kwanzas(valor), ordem[0].Justificacao);
            Assert.Equal(4, ordem.Count);
            Assert.All(ordem.Skip(1), o => Assert.False(string.IsNullOrWhiteSpace(o.Justificacao)));
        }
        finally
        {
            await admin.DeleteAsync($"/api/demo/silos/{s2}/cenario");
        }
    }

    [Fact]
    public async Task HU12_operador_de_Benguela_nao_ve_a_ordem_de_escoamento_do_Lobito()
    {
        var (benguela, lobito) = await api.UnidadesAsync();
        var operador = api.Cliente(ApiFabrica.Operador);

        Assert.Equal(HttpStatusCode.Forbidden, (await operador.GetAsync($"/api/escoamento?unidadeId={lobito}")).StatusCode);
        var todas = await operador.GetFromJsonAsync<List<EscoamentoItem>>("/api/escoamento", Json);
        Assert.All(todas!, o => Assert.StartsWith("S", o.Codigo)); // só silos de Benguela (S1–S4), nenhum L1/L2
        Assert.Equal(HttpStatusCode.Forbidden, (await operador.GetAsync($"/api/unidades/{lobito}/arejamento")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await operador.GetAsync($"/api/unidades/{benguela}/meteorologia")).StatusCode);
    }

    [Fact]
    public async Task HU04_RF25_com_noites_frescas_recomenda_janela_com_energia_e_regista_a_decisao()
    {
        var s1 = await SiloAsync("S1");
        var (benguela, _) = await api.UnidadesAsync();
        var admin = api.Cliente();
        // Histórico saudável no S1, para haver temperatura do grão (~24 °C).
        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync($"/api/demo/silos/{s1}/cenario")).StatusCode);

        var arejamento = await api.Cliente(ApiFabrica.Gestor).GetFromJsonAsync<ArejamentoItem>($"/api/unidades/{benguela}/arejamento", Json);
        Assert.StartsWith("Demonstração", arejamento!.Fonte);
        Assert.Equal(48, arejamento.Previsao.Count);

        var silo = arejamento.Silos.Single(s => s.Codigo == "S1");
        Assert.InRange(silo.TemperaturaGrao!.Value, 22, 26);
        var janela = silo.Recomendada!;
        Assert.True(janela.Horas >= 2);
        Assert.Equal(15 * janela.Horas, janela.EnergiaKWh); // 15 kW × horas
        Assert.Contains("kWh", silo.Explicacao);

        // RF-25: o operador aceita a janela; depois marca-a como executada.
        var operador = api.Cliente(ApiFabrica.Operador);
        var aceite = await (await operador.PostAsJsonAsync($"/api/silos/{s1}/arejamento/decisoes",
                new { inicio = janela.Inicio, fim = janela.Fim, energiaKWh = janela.EnergiaKWh, aceitar = true }, Json))
            .Content.ReadFromJsonAsync<DecisaoItem>(Json);
        Assert.Equal(("Aceite", "Operador de Benguela"), (aceite!.Estado, aceite.RegistadaPor));

        var executada = await (await operador.PostAsync($"/api/silos/{s1}/arejamento/decisoes/{aceite.Id}/executada", null))
            .Content.ReadFromJsonAsync<DecisaoItem>(Json);
        Assert.Equal("Executada", executada!.Estado);

        // Rejeitar sem motivo → 400.
        var semMotivo = await operador.PostAsJsonAsync($"/api/silos/{s1}/arejamento/decisoes",
            new { inicio = janela.Inicio, fim = janela.Fim, energiaKWh = janela.EnergiaKWh, aceitar = false }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, semMotivo.StatusCode);

        // O Director não regista decisões.
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Cliente(ApiFabrica.Director).PostAsJsonAsync($"/api/silos/{s1}/arejamento/decisoes",
            new { inicio = janela.Inicio, fim = janela.Fim, energiaKWh = 1, aceitar = true }, Json)).StatusCode);
    }
}
