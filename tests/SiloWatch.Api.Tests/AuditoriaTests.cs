using System.Net;
using System.Net.Http.Json;
using SiloWatch.Contracts;

namespace SiloWatch.Api.Tests;

/// <summary>RF-36: as alterações de parâmetros e de configuração ficam registadas, com quem, quando, antes e depois.</summary>
[Collection(ColeccaoApi.Nome)]
public sealed class AuditoriaTests(ApiFabrica api)
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = ApiGateway.OpcoesJson;

    public sealed record RegistoItem(DateTimeOffset DataHora, string Utilizador, string? Perfil, string Entidade, string Alvo,
        string Accao, string? Campo, string? ValorAnterior, string? ValorNovo, Guid? SiloId);
    public sealed record GatewayItem(Guid Id, string Nome);
    public sealed record ConectorItem(Guid Id, string Nome, string Tipo);
    public sealed record GatewayDetalheItem(List<ConectorItem> Conectores);

    private async Task<List<RegistoItem>> AuditoriaAsync(string consulta) =>
        (await api.Cliente(ApiFabrica.Tecnico).GetFromJsonAsync<List<RegistoItem>>($"/api/auditoria?{consulta}", Json))!;

    [Fact]
    public async Task Mudar_e_remover_um_parametro_do_silo_fica_registado_com_quem_antes_e_depois()
    {
        var (benguela, _) = await api.UnidadesAsync();
        var silos = await api.Cliente().GetFromJsonAsync<List<ApiFabrica.SiloItem>>($"/api/unidades/{benguela}/silos", Json);
        var s1 = silos!.Single(s => s.Codigo == "S1").Id;
        var gestor = api.Cliente(ApiFabrica.Gestor);

        Assert.Equal(HttpStatusCode.OK, (await gestor.PutAsJsonAsync($"/api/silos/{s1}/parametros/TemperaturaCritica", new { valor = 34 }, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await gestor.PutAsJsonAsync($"/api/silos/{s1}/parametros/TemperaturaCritica", new { valor = 35.5 }, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await gestor.DeleteAsync($"/api/silos/{s1}/parametros/TemperaturaCritica")).StatusCode);

        var historico = (await AuditoriaAsync($"siloId={s1}&entidade=Parâmetro do silo")).Where(r => r.Campo == "TemperaturaCritica").ToList();
        var todos = await AuditoriaAsync($"siloId={s1}");
        Assert.True(historico.Count >= 3, string.Join(" || ", todos.Select(r => $"{r.Entidade} | {r.Alvo} | {r.Accao} | {r.Campo} | {r.ValorAnterior} -> {r.ValorNovo}")));
        // O mais recente primeiro: removido (35,5 → volta ao tipo de grão), alterado (34 → 35,5), criado (34).
        Assert.Equal(("Removido", "35,5"), (historico[0].Accao, historico[0].ValorAnterior));
        Assert.Equal(("Alterado", "34", "35,5"), (historico[1].Accao, historico[1].ValorAnterior, historico[1].ValorNovo));
        Assert.Equal(("Criado", "34"), (historico[2].Accao, historico[2].ValorNovo));
        Assert.All(historico.Take(3), r =>
        {
            Assert.Equal("Gestor da Moagem", r.Utilizador);
            Assert.Equal("Gestor", r.Perfil);
            Assert.Equal("Silo S1 · TemperaturaCritica", r.Alvo);
        });
    }

    [Fact]
    public async Task Criar_um_utilizador_regista_o_utilizador_e_os_acessos_sem_a_palavra_passe()
    {
        var (_, lobito) = await api.UnidadesAsync();
        var email = $"audit.{Guid.NewGuid():N}@lobito-exemplo.ao";

        var criado = await api.Cliente().PostAsJsonAsync("/api/utilizadores",
            new { nome = "Auditado", email, perfil = "Operador", palavraPasse = "Segredo!2026", unidades = new[] { lobito } }, Json);
        Assert.Equal(HttpStatusCode.Created, criado.StatusCode);

        var registos = await AuditoriaAsync($"texto={email}");
        Assert.Contains(registos, r => r.Entidade == "Utilizador" && r.Accao == "Criado" && r.ValorNovo == "Auditado, Operador" && r.Utilizador == "Administrador");
        Assert.Contains(registos, r => r.Entidade == "Acesso a unidade" && r.ValorNovo == "Armazém do Lobito");
        Assert.DoesNotContain(registos, r => (r.ValorNovo ?? "").Contains("Segredo") || (r.ValorAnterior ?? "").Contains("Segredo"));
    }

    [Fact]
    public async Task Configuracao_de_conector_fica_registada_com_a_palavra_passe_escondida()
    {
        var (benguela, _) = await api.UnidadesAsync();
        var tecnico = api.Cliente(ApiFabrica.Tecnico);
        var gateway = (await tecnico.GetFromJsonAsync<List<GatewayItem>>($"/api/unidades/{benguela}/gateways", Json))!.First();
        var opcUa = (await tecnico.GetFromJsonAsync<GatewayDetalheItem>($"/api/gateways/{gateway.Id}", Json))!.Conectores.Single(c => c.Tipo == "OpcUa");

        var resposta = await tecnico.PutAsJsonAsync($"/api/conectores/{opcUa.Id}/configuracao", new
        {
            configuracao = new { url = "opc.tcp://localhost:50000", usarSeguranca = false, utilizador = "leitura", palavraPasse = "MuitoSecreta123" }
        }, Json);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var registo = (await AuditoriaAsync("entidade=Conector")).First(r => r.Campo == "ConfiguracaoJson" && r.Alvo == $"Conector {opcUa.Nome}");
        Assert.Equal("Técnico TECNIMIL", registo.Utilizador);
        Assert.Contains("\"palavraPasse\":\"***\"", registo.ValorNovo);
        Assert.DoesNotContain("MuitoSecreta123", registo.ValorNovo);
    }

    [Fact]
    public async Task So_o_Tecnico_e_o_Administrador_veem_a_auditoria()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Cliente(ApiFabrica.Gestor).GetAsync("/api/auditoria")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Cliente(ApiFabrica.Director).GetAsync("/api/auditoria")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.Cliente(ApiFabrica.Admin).GetAsync("/api/auditoria")).StatusCode);
    }
}
