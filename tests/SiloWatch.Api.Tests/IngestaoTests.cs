using System.Net;
using System.Net.Http.Json;
using SiloWatch.Connectors;
using SiloWatch.Contracts;

namespace SiloWatch.Api.Tests;

/// <summary>RF-09, RNF-05 e RNF-07: autenticação do gateway e ingestão idempotente.</summary>
[Collection(ColeccaoApi.Nome)]
public sealed class IngestaoTests(ApiFabrica api)
{
    private static readonly DateTimeOffset Base = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    private static LoteLeituras Lote(IEnumerable<Guid> sensores, DateTimeOffset quando, int pendentes = 0) =>
        new(pendentes, sensores.Select(s => new LeituraEnvio(s, quando, 24.5, QualidadeLeitura.Boa)).ToList());

    private static async Task<ResultadoIngestao> Enviar(HttpClient http, LoteLeituras lote)
    {
        var resposta = await http.PostAsJsonAsync(ApiGateway.RotaLeituras, lote, ApiGateway.OpcoesJson);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<ResultadoIngestao>(ApiGateway.OpcoesJson))!;
    }

    [Fact]
    public async Task Pedido_sem_chave_e_recusado_com_401()
    {
        var resposta = await api.CreateClient().GetAsync(ApiGateway.RotaConfiguracao);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Pedido_com_chave_errada_e_recusado_com_401()
    {
        var resposta = await api.ClienteGateway("swg_chave_que_nao_existe_000000000000000").GetAsync(ApiGateway.RotaConfiguracao);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Configuracao_traz_o_simulador_com_os_192_sensores_de_Benguela()
    {
        var configuracao = await api.ClienteGateway()
            .GetFromJsonAsync<ConfiguracaoGateway>(ApiGateway.RotaConfiguracao, ApiGateway.OpcoesJson);

        Assert.Equal("Moagem de Benguela", configuracao!.Unidade);
        var conector = Assert.Single(configuracao.Conectores); // o OPC UA está inactivo
        Assert.Equal(TipoConector.Simulador, conector.Tipo);
        Assert.Equal(4 * 6 * 8, conector.Mapeamentos.Count);
        Assert.Contains(conector.Mapeamentos, m => m.Endereco == "S3.C2.N4" && m.Cabo == 2 && m.Nivel == 4);
    }

    [Fact]
    public async Task Reenviar_o_mesmo_lote_nao_duplica_leituras()
    {
        var (benguela, _) = await api.UnidadesAsync();
        var sensores = (await api.SensoresAsync(benguela, "S1")).Take(10).ToList();
        var http = api.ClienteGateway();
        var lote = Lote(sensores, Base);

        var primeiro = await Enviar(http, lote);
        var segundo = await Enviar(http, lote); // a resposta "perdeu-se" e o gateway reenviou

        Assert.Equal(10, primeiro.Gravadas);
        Assert.Equal(0, segundo.Gravadas);
        Assert.Equal(10, segundo.Duplicadas);
    }

    [Fact]
    public async Task Leitura_repetida_dentro_do_mesmo_lote_conta_como_duplicada()
    {
        var (benguela, _) = await api.UnidadesAsync();
        var sensor = (await api.SensoresAsync(benguela, "S2"))[0];
        // Mesma hora com milissegundos diferentes: depois de normalizada ao segundo é a mesma leitura.
        var lote = new LoteLeituras(0,
        [
            new LeituraEnvio(sensor, Base.AddMilliseconds(100), 24, QualidadeLeitura.Boa),
            new LeituraEnvio(sensor, Base.AddMilliseconds(900), 24, QualidadeLeitura.Boa)
        ]);

        var resultado = await Enviar(api.ClienteGateway(), lote);

        Assert.Equal(1, resultado.Gravadas);
        Assert.Equal(1, resultado.Duplicadas);
    }

    [Fact]
    public async Task Sensor_de_outra_unidade_e_rejeitado()
    {
        var (_, lobito) = await api.UnidadesAsync();
        var sensorDoLobito = (await api.SensoresAsync(lobito, "L1"))[0];

        var resultado = await Enviar(api.ClienteGateway(), Lote([sensorDoLobito], Base));

        Assert.Equal(0, resultado.Gravadas);
        var rejeitada = Assert.Single(resultado.Rejeitadas);
        Assert.Contains("outra unidade", rejeitada.Motivo);
    }

    [Fact]
    public async Task Leitura_no_futuro_e_rejeitada()
    {
        var (benguela, _) = await api.UnidadesAsync();
        var sensor = (await api.SensoresAsync(benguela, "S3"))[0];

        var resultado = await Enviar(api.ClienteGateway(), Lote([sensor], DateTimeOffset.UtcNow.AddHours(2)));

        Assert.Single(resultado.Rejeitadas);
    }

    [Fact]
    public async Task Lote_acima_do_maximo_e_recusado_com_400()
    {
        var lote = new LoteLeituras(0, Enumerable.Range(0, ApiGateway.MaximoLeiturasPorLote + 1)
            .Select(i => new LeituraEnvio(Guid.NewGuid(), Base.AddSeconds(i), 1, QualidadeLeitura.Boa)).ToList());

        var resposta = await api.ClienteGateway().PostAsJsonAsync(ApiGateway.RotaLeituras, lote, ApiGateway.OpcoesJson);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Leituras_gravadas_aparecem_na_serie_do_sensor_sem_buracos()
    {
        var (benguela, _) = await api.UnidadesAsync();
        var sensor = (await api.SensoresAsync(benguela, "S4"))[5];
        var http = api.ClienteGateway();
        for (var i = 0; i < 6; i++)
            await Enviar(http, Lote([sensor], Base.AddMinutes(10 * i)));

        var serie = await api.CreateClient().GetFromJsonAsync<Serie>(
            $"/api/sensores/{sensor}/leituras?desde={Uri.EscapeDataString(Base.ToString("O"))}&ate={Uri.EscapeDataString(Base.AddHours(1).ToString("O"))}",
            ApiGateway.OpcoesJson);

        Assert.Equal(6, serie!.Total);
        Assert.Equal(TimeSpan.FromMinutes(10), serie.MaiorIntervaloSemLeituras);
    }

    private sealed record Serie(int Total, TimeSpan? MaiorIntervaloSemLeituras);
}
