using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using SiloWatch.Application.Relatorios;
using SiloWatch.Contracts;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Api.Tests;

/// <summary>RF-32: relatório semanal do silo em PDF (conteúdo e ficheiro).</summary>
[Collection(ColeccaoApi.Nome)]
public sealed class RelatorioTests(ApiFabrica api)
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = ApiGateway.OpcoesJson;

    private async Task<(Guid Benguela, Guid Lobito, Guid S2, Guid L1)> IdsAsync()
    {
        var (benguela, lobito) = await api.UnidadesAsync();
        var silosB = await api.Cliente().GetFromJsonAsync<List<ApiFabrica.SiloItem>>($"/api/unidades/{benguela}/silos", Json);
        var silosL = await api.Cliente().GetFromJsonAsync<List<ApiFabrica.SiloItem>>($"/api/unidades/{lobito}/silos", Json);
        return (benguela, lobito, silosB!.Single(s => s.Codigo == "S2").Id, silosL!.Single(s => s.Codigo == "L1").Id);
    }

    [Fact]
    public async Task Relatorio_de_um_silo_com_ponto_quente_tem_alertas_temperatura_stock_e_escoamento_e_sai_em_PDF()
    {
        var (_, _, s2, l1) = await IdsAsync();
        var admin = api.Cliente();
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"/api/demo/silos/{s2}/cenario", new { tipo = "PontoQuente" }, Json)).StatusCode);

        try
        {
            // O conteúdo (o que o PDF mostra).
            await using (var scope = api.Services.CreateAsyncScope())
            {
                var r = (await scope.ServiceProvider.GetRequiredService<RelatorioService>().GerarAsync(s2, null, default))!;
                Assert.Equal("S2", r.Silo);
                Assert.Equal(TimeSpan.FromDays(7), r.Ate - r.Desde);
                Assert.Equal(EstadoSilo.Atencao, r.Resumo.Estado);
                Assert.Contains(r.Alertas, a => a.Sensor == "S2.C2.N4" && a.Problema == "temperatura a subir depressa");
                Assert.True(r.Temperaturas.Count >= 90); // 96 h de histórico, hora a hora
                Assert.Equal("S2.C2.N4", r.SensoresMaisQuentes[0].Endereco);
                Assert.Equal(600, r.Stock.Final);
                Assert.Equal(1, r.Stock.PosicaoEscoamento);
                Assert.Contains("Semana com", r.Resumo.Frase);
            }

            // O ficheiro: o Director também pode descarregá-lo.
            var resposta = await api.Cliente(ApiFabrica.Director).GetAsync($"/api/silos/{s2}/relatorio");
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            Assert.Equal("application/pdf", resposta.Content.Headers.ContentType?.MediaType);
            Assert.StartsWith("SiloWatch-S2-", resposta.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
            var bytes = await resposta.Content.ReadAsByteArrayAsync();
            Assert.True(bytes.Length > 10_000);
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));

            // Uma semana escolhida (segunda a domingo).
            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/silos/{s2}/relatorio?semana=2026-11-23")).StatusCode);

            // HU-12: o operador de Benguela não tira relatórios do Lobito.
            Assert.Equal(HttpStatusCode.Forbidden, (await api.Cliente(ApiFabrica.Operador).GetAsync($"/api/silos/{l1}/relatorio")).StatusCode);
        }
        finally
        {
            await admin.DeleteAsync($"/api/demo/silos/{s2}/cenario");
        }
    }

    [Theory]
    [InlineData("2026-11-23", "2026-11-22T23:00:00Z")] // segunda-feira 00:00 em Luanda = domingo 23:00 UTC
    [InlineData("2026-11-26", "2026-11-22T23:00:00Z")] // quinta-feira da mesma semana
    [InlineData("2026-11-29", "2026-11-22T23:00:00Z")] // domingo da mesma semana
    public void A_semana_vai_de_segunda_a_domingo_na_hora_de_Luanda(string dia, string inicioEsperado)
    {
        var agora = new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

        var (desde, ate) = RelatorioService.PeriodoDe(DateOnly.Parse(dia), agora);

        Assert.Equal(DateTimeOffset.Parse(inicioEsperado), desde);
        Assert.Equal(desde.AddDays(7), ate);
    }
}
