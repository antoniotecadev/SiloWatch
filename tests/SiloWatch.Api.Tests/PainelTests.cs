using System.Net;
using System.Net.Http.Json;
using SiloWatch.Contracts;

namespace SiloWatch.Api.Tests;

/// <summary>RF-28 a RF-30 e RNF-11: visão geral, mapa de calor, gráfico com previsão e eventos em tempo real.</summary>
[Collection(ColeccaoApi.Nome)]
public sealed class PainelTests(ApiFabrica api)
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = ApiGateway.OpcoesJson;

    public sealed record SensorMapaItem(Guid Id, string Endereco, int Nivel, string Estado, double? Temperatura, double? VelocidadeGrausDia, string? Motivo);
    public sealed record CaboMapaItem(int Numero, double PosicaoX, double PosicaoY, List<SensorMapaItem> Sensores);
    public sealed record LimitesItem(double TemperaturaAtencao, double TemperaturaCritica);
    public sealed record MapaItem(string Codigo, int NumeroCabos, int NumeroNiveis, string Estado, LimitesItem Limites, List<CaboMapaItem> Cabos);
    public sealed record PontoHoraItem(DateTimeOffset Hora, double Media, double Minimo, double Maximo, int Leituras);
    public sealed record PontoPrevisaoItem(DateTimeOffset DataHora, double Temperatura);
    public sealed record GraficoItem(string Endereco, string Estado, double? VelocidadeGrausDia, DateTimeOffset? CriticoPrevistoEm,
        LimitesItem Limites, List<PontoHoraItem> Historico, List<PontoPrevisaoItem> Previsao);
    public sealed record PainelSiloItem(Guid Id, string Codigo, string Estado, int IndiceRisco, int TotalSensores);
    public sealed record PainelGatewayItem(string Nome, string Estado);
    public sealed record PainelUnidadeItem(string Nome, List<PainelGatewayItem> Gateways, List<PainelSiloItem> Silos);
    public sealed record PainelItem(List<PainelUnidadeItem> Unidades);

    private async Task<Guid> SiloAsync(string codigo)
    {
        var (benguela, _) = await api.UnidadesAsync();
        var silos = await api.Cliente().GetFromJsonAsync<List<ApiFabrica.SiloItem>>($"/api/unidades/{benguela}/silos", Json);
        return silos!.Single(s => s.Codigo == codigo).Id;
    }

    [Fact]
    public async Task HU01_painel_mostra_cada_unidade_com_os_seus_silos_e_gateways()
    {
        var painel = await api.Cliente(ApiFabrica.Gestor).GetFromJsonAsync<PainelItem>("/api/painel", Json);

        var benguela = painel!.Unidades.Single(u => u.Nome == "Moagem de Benguela");
        Assert.Equal(["S1", "S2", "S3", "S4"], benguela.Silos.Select(s => s.Codigo));
        Assert.All(benguela.Silos, s => Assert.Equal(48, s.TotalSensores));
        Assert.Contains(benguela.Gateways, g => g.Nome == "Gateway Benguela");
        Assert.Equal(2, painel.Unidades.Single(u => u.Nome == "Armazém do Lobito").Silos.Count);
    }

    [Fact]
    public async Task HU03_mapa_de_calor_e_grafico_mostram_o_ponto_quente_com_previsao()
    {
        var s2 = await SiloAsync("S2");
        var admin = api.Cliente();
        var cenario = await admin.PostAsJsonAsync($"/api/demo/silos/{s2}/cenario", new { tipo = "PontoQuente" }, Json);
        Assert.Equal(HttpStatusCode.OK, cenario.StatusCode);

        try
        {
            // Mapa: 6 cabos × 8 níveis, o S2.C2.N4 em Atenção e os outros normais.
            var mapa = await admin.GetFromJsonAsync<MapaItem>($"/api/silos/{s2}/mapa", Json);
            Assert.Equal((6, 8), (mapa!.NumeroCabos, mapa.NumeroNiveis));
            Assert.Equal(28, mapa.Limites.TemperaturaAtencao);
            var sensores = mapa.Cabos.SelectMany(c => c.Sensores).ToList();
            var quente = sensores.Single(s => s.Endereco == "S2.C2.N4");
            Assert.Equal("Atencao", quente.Estado);
            Assert.NotNull(quente.Motivo);
            // Os vizinhos também aquecem (no simulador, a metade da velocidade): conforme a hora do dia, um deles
            // pode passar o limite de atenção. Fora do ponto quente e dos seus vizinhos, tudo normal.
            var vizinhos = new[] { "S2.C2.N4", "S2.C2.N3", "S2.C2.N5", "S2.C1.N4", "S2.C3.N4" };
            Assert.All(sensores.Where(s => s.Estado != "Normal"), s => Assert.Contains(s.Endereco, vizinhos));

            // Gráfico: 72 h de médias horárias, limites e previsão até ao crítico.
            var grafico = await admin.GetFromJsonAsync<GraficoItem>($"/api/sensores/{quente.Id}/grafico", Json);
            Assert.InRange(grafico!.Historico.Count, 70, 74);
            Assert.All(grafico.Historico, h => Assert.True(h.Minimo <= h.Media && h.Media <= h.Maximo));
            Assert.Equal(32, grafico.Limites.TemperaturaCritica);
            Assert.NotEmpty(grafico.Previsao);
            Assert.True(grafico.Previsao[^1].Temperatura > grafico.Previsao[0].Temperatura);
            Assert.NotNull(grafico.CriticoPrevistoEm);
            Assert.InRange(grafico.CriticoPrevistoEm!.Value, DateTimeOffset.UtcNow.AddDays(2), DateTimeOffset.UtcNow.AddDays(6));
        }
        finally
        {
            await admin.DeleteAsync($"/api/demo/silos/{s2}/cenario");
        }
    }

    [Fact]
    public async Task RNF11_o_ecra_recebe_um_evento_quando_o_silo_e_reanalisado()
    {
        var s1 = await SiloAsync("S1");
        var http = api.Cliente(ApiFabrica.Operador);
        using var tempo = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        using var resposta = await http.GetAsync("/api/eventos", HttpCompletionOption.ResponseHeadersRead, tempo.Token);
        Assert.Equal("text/event-stream", resposta.Content.Headers.ContentType?.MediaType);
        await using var corpo = await resposta.Content.ReadAsStreamAsync(tempo.Token);
        using var leitor = new StreamReader(corpo);
        Assert.StartsWith(":", await leitor.ReadLineAsync(tempo.Token)); // ": ligado"

        // O Gestor reanalisa o S1; o Operador (Benguela) tem de receber o evento.
        _ = api.Cliente(ApiFabrica.Gestor).PostAsync($"/api/silos/{s1}/analise", null, tempo.Token);

        string? linha;
        do
        {
            linha = await leitor.ReadLineAsync(tempo.Token);
        } while (linha is not null && !(linha.StartsWith("data:") && linha.Contains(s1.ToString())));

        Assert.NotNull(linha);
        Assert.Contains("\"tipo\":\"analise\"", linha);
    }
}
