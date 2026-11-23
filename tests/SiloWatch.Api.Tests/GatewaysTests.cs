using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using SiloWatch.Connectors;
using SiloWatch.Contracts;

namespace SiloWatch.Api.Tests;

/// <summary>RF-06, RF-11, HU-09, HU-10 e RNF-05: gerir gateways, chaves, conectores e mapeamentos.</summary>
[Collection(ColeccaoApi.Nome)]
public sealed class GatewaysTests(ApiFabrica api)
{
    private async Task<(Guid Id, string Chave)> CriarGatewayAsync(Guid unidadeId, string nome)
    {
        var resposta = await api.CreateClient().PostAsJsonAsync($"/api/unidades/{unidadeId}/gateways", new { nome });
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        return (corpo.GetProperty("gateway").GetProperty("id").GetGuid(), corpo.GetProperty("chave").GetString()!);
    }

    private async Task<JsonElement> EstadoAsync(Guid unidadeId, Guid gatewayId)
    {
        var lista = await api.CreateClient().GetFromJsonAsync<JsonElement>($"/api/unidades/{unidadeId}/gateways");
        return lista.EnumerateArray().Single(g => g.GetProperty("id").GetGuid() == gatewayId);
    }

    [Fact]
    public async Task Gateway_novo_funciona_com_a_chave_que_recebeu()
    {
        var (_, lobito) = await api.UnidadesAsync();
        var (_, chave) = await CriarGatewayAsync(lobito, "Gateway Lobito A");

        var configuracao = await api.ClienteGateway(chave)
            .GetFromJsonAsync<ConfiguracaoGateway>(ApiGateway.RotaConfiguracao, ApiGateway.OpcoesJson);

        Assert.Equal("Armazém do Lobito", configuracao!.Unidade);
        Assert.Empty(configuracao.Conectores);
    }

    [Fact]
    public async Task Regenerar_a_chave_revoga_a_antiga()
    {
        var (_, lobito) = await api.UnidadesAsync();
        var (id, antiga) = await CriarGatewayAsync(lobito, "Gateway Lobito B");

        var resposta = await api.CreateClient().PostAsync($"/api/gateways/{id}/chave", null);
        var nova = (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("chave").GetString()!;

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.ClienteGateway(antiga).GetAsync(ApiGateway.RotaConfiguracao)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.ClienteGateway(nova).GetAsync(ApiGateway.RotaConfiguracao)).StatusCode);
    }

    [Fact]
    public async Task Gateway_desactivado_e_recusado_mesmo_com_a_chave_certa()
    {
        var (_, lobito) = await api.UnidadesAsync();
        var (id, chave) = await CriarGatewayAsync(lobito, "Gateway Lobito C");

        await api.CreateClient().PostAsync($"/api/gateways/{id}/desactivar", null);

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.ClienteGateway(chave).GetAsync(ApiGateway.RotaConfiguracao)).StatusCode);
    }

    [Fact]
    public async Task Painel_mostra_o_gateway_online_e_as_leituras_pendentes()
    {
        var (_, lobito) = await api.UnidadesAsync();
        var (id, chave) = await CriarGatewayAsync(lobito, "Gateway Lobito D");
        Assert.Equal("NuncaLigou", (await EstadoAsync(lobito, id)).GetProperty("estado").GetString());

        // Sinal de vida: lote vazio a dizer que tem 37 leituras por enviar.
        await api.ClienteGateway(chave).PostAsJsonAsync(ApiGateway.RotaLeituras, new LoteLeituras(37, []), ApiGateway.OpcoesJson);

        var estado = await EstadoAsync(lobito, id);
        Assert.Equal("Online", estado.GetProperty("estado").GetString());
        Assert.Equal(37, estado.GetProperty("leiturasPendentes").GetInt32());
    }

    [Fact]
    public async Task Conector_novo_so_aparece_ao_gateway_depois_de_activado()
    {
        var (_, lobito) = await api.UnidadesAsync();
        var (id, chave) = await CriarGatewayAsync(lobito, "Gateway Lobito E");
        var http = api.CreateClient();

        var criado = await (await http.PostAsJsonAsync($"/api/gateways/{id}/conectores",
                new { nome = "PLC", tipo = "OpcUa", configuracao = new { url = "opc.tcp://plc:4840" } }))
            .Content.ReadFromJsonAsync<JsonElement>();
        var conectorId = criado.GetProperty("id").GetGuid();
        await http.PostAsJsonAsync($"/api/conectores/{conectorId}/mapeamentos/automatico",
            new { silo = "L1", modelo = "ns=3;s=Lobito.{endereco}" });

        async Task<int> ConectoresVistos() => (await api.ClienteGateway(chave)
            .GetFromJsonAsync<ConfiguracaoGateway>(ApiGateway.RotaConfiguracao, ApiGateway.OpcoesJson))!.Conectores.Count;

        Assert.Equal(0, await ConectoresVistos());
        await http.PostAsync($"/api/conectores/{conectorId}/activar", null);
        Assert.Equal(1, await ConectoresVistos());

        var configuracao = await api.ClienteGateway(chave)
            .GetFromJsonAsync<ConfiguracaoGateway>(ApiGateway.RotaConfiguracao, ApiGateway.OpcoesJson);
        var conector = configuracao!.Conectores[0];
        Assert.Equal(TipoConector.OpcUa, conector.Tipo);
        Assert.Equal(8 * 10, conector.Mapeamentos.Count);
        Assert.Contains(conector.Mapeamentos, m => m.Endereco == "ns=3;s=Lobito.L1.C1.N1");
    }

    [Fact]
    public async Task Importar_csv_aceita_enderecos_opc_com_ponto_e_virgula()
    {
        var (_, lobito) = await api.UnidadesAsync();
        var (id, _) = await CriarGatewayAsync(lobito, "Gateway Lobito F");
        var http = api.CreateClient();
        var conectorId = (await (await http.PostAsJsonAsync($"/api/gateways/{id}/conectores",
                new { nome = "PLC", tipo = "OpcUa", configuracao = new { url = "opc.tcp://plc:4840" } }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        const string csv = """
            sensor;endereco
            # comentário
            L2.C1.N1;ns=2;s=Silo2.Cabo1.Nivel1
            L2.C1.N2;ns=2;s=Silo2.Cabo1.Nivel2
            """;
        var resposta = await http.PostAsync($"/api/conectores/{conectorId}/mapeamentos/csv",
            new StringContent(csv, Encoding.UTF8, "text/csv"));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var mapeamentos = await http.GetFromJsonAsync<JsonElement>($"/api/conectores/{conectorId}/mapeamentos");
        Assert.Contains(mapeamentos.EnumerateArray(), m =>
            m.GetProperty("sensor").GetString() == "L2.C1.N1" &&
            m.GetProperty("endereco").GetString() == "ns=2;s=Silo2.Cabo1.Nivel1");
    }

    [Fact]
    public async Task Csv_com_sensor_inexistente_nao_grava_nada_e_diz_porque()
    {
        var (_, lobito) = await api.UnidadesAsync();
        var (id, _) = await CriarGatewayAsync(lobito, "Gateway Lobito G");
        var http = api.CreateClient();
        var conectorId = (await (await http.PostAsJsonAsync($"/api/gateways/{id}/conectores",
                new { nome = "PLC", tipo = "OpcUa", configuracao = new { url = "opc.tcp://plc:4840" } }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var resposta = await http.PostAsync($"/api/conectores/{conectorId}/mapeamentos/csv",
            new StringContent("L1.C1.N1;ns=2;s=A\nS1.C1.N1;ns=2;s=B", Encoding.UTF8, "text/csv")); // S1 é de Benguela

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains("S1.C1.N1", await resposta.Content.ReadAsStringAsync());
        var mapeamentos = await http.GetFromJsonAsync<JsonElement>($"/api/conectores/{conectorId}/mapeamentos");
        Assert.Equal(0, mapeamentos.GetArrayLength());
    }

    [Fact]
    public async Task Configuracao_invalida_do_conector_devolve_400_em_portugues()
    {
        var (_, lobito) = await api.UnidadesAsync();
        var (id, _) = await CriarGatewayAsync(lobito, "Gateway Lobito H");

        var resposta = await api.CreateClient().PostAsJsonAsync($"/api/gateways/{id}/conectores",
            new { nome = "PLC", tipo = "OpcUa", configuracao = new[] { 1, 2 } });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains("objecto JSON", await resposta.Content.ReadAsStringAsync());
    }
}
