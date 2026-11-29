using System.Net;
using System.Net.Http.Json;
using SiloWatch.Contracts;

namespace SiloWatch.Api.Tests;

/// <summary>RF-34, RF-35, RNF-04, RNF-05 e HU-12: autenticação, perfis e acesso por unidade.</summary>
[Collection(ColeccaoApi.Nome)]
public sealed class SegurancaTests(ApiFabrica api)
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = ApiGateway.OpcoesJson;

    public sealed record UnidadeItem(Guid Id, string Nome);
    public sealed record UtilizadorItem(Guid Id, string Nome, string Email, string Perfil, bool VeTodasAsUnidades, List<UnidadeItem> Unidades);
    public sealed record SessaoItem(string Token, DateTimeOffset ExpiraEm, UtilizadorItem Utilizador);
    public sealed record PainelUnidadeItem(Guid Id, string Nome);
    public sealed record PainelItem(List<PainelUnidadeItem> Unidades);

    private async Task<Guid> SiloAsync(string codigo, bool lobito = false)
    {
        var (benguela, armazem) = await api.UnidadesAsync();
        var silos = await api.Cliente().GetFromJsonAsync<List<ApiFabrica.SiloItem>>($"/api/unidades/{(lobito ? armazem : benguela)}/silos", Json);
        return silos!.Single(s => s.Codigo == codigo).Id;
    }

    [Theory]
    [InlineData("/api/painel")]
    [InlineData("/api/clientes")]
    [InlineData("/api/alertas")]
    [InlineData("/api/auth/eu")]
    public async Task Sem_token_responde_401(string rota)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync(rota)).StatusCode);
    }

    [Fact]
    public async Task Login_com_palavra_passe_errada_responde_401_e_com_a_certa_devolve_token_e_perfil()
    {
        var http = api.CreateClient();

        var errado = await http.PostAsJsonAsync("/api/auth/login", new { email = ApiFabrica.Gestor, palavraPasse = "Errada!123" });
        Assert.Equal(HttpStatusCode.Unauthorized, errado.StatusCode);

        var certo = await http.PostAsJsonAsync("/api/auth/login", new { email = ApiFabrica.Gestor, palavraPasse = ApiFabrica.PalavraPasse });
        var sessao = await certo.Content.ReadFromJsonAsync<SessaoItem>(Json);
        Assert.False(string.IsNullOrWhiteSpace(sessao!.Token));
        Assert.Equal("Gestor", sessao.Utilizador.Perfil);
        Assert.True(sessao.ExpiraEm > DateTimeOffset.UtcNow.AddHours(7));
    }

    [Fact]
    public async Task HU12_operador_de_Benguela_recebe_403_num_silo_do_Lobito_mesmo_sem_link_no_ecra()
    {
        var operador = api.Cliente(ApiFabrica.Operador);
        var l1 = await SiloAsync("L1", lobito: true);
        var s1 = await SiloAsync("S1");

        Assert.Equal(HttpStatusCode.Forbidden, (await operador.GetAsync($"/api/silos/{l1}/mapa")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await operador.GetAsync($"/api/silos/{l1}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await operador.GetAsync($"/api/silos/{s1}/mapa")).StatusCode);

        var (_, lobito) = await api.UnidadesAsync();
        var resposta = await operador.GetAsync($"/api/unidades/{lobito}/silos");
        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        Assert.Contains("Não tem acesso", await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RF35_o_painel_e_as_listas_so_mostram_as_unidades_permitidas()
    {
        var doOperador = await api.Cliente(ApiFabrica.Operador).GetFromJsonAsync<PainelItem>("/api/painel", Json);
        Assert.Equal(["Moagem de Benguela"], doOperador!.Unidades.Select(u => u.Nome));

        var doGestor = await api.Cliente(ApiFabrica.Gestor).GetFromJsonAsync<PainelItem>("/api/painel", Json);
        Assert.Equal(2, doGestor!.Unidades.Count);

        var clientes = await api.Cliente(ApiFabrica.Operador).GetFromJsonAsync<List<ApiFabrica.Item>>("/api/clientes", Json);
        var unidades = await api.Cliente(ApiFabrica.Operador).GetFromJsonAsync<List<ApiFabrica.Item>>($"/api/clientes/{clientes![0].Id}/unidades", Json);
        Assert.Equal(["Moagem de Benguela"], unidades!.Select(u => u.Nome));
    }

    [Fact]
    public async Task Cada_perfil_so_faz_o_que_lhe_compete()
    {
        var s1 = await SiloAsync("S1");
        var qualquer = Guid.NewGuid();

        // O Director só lê: não trata alertas nem muda parâmetros.
        var director = api.Cliente(ApiFabrica.Director);
        Assert.Equal(HttpStatusCode.Forbidden, (await director.PostAsync($"/api/alertas/{qualquer}/reconhecer", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await director.PutAsJsonAsync($"/api/silos/{s1}/parametros/TemperaturaCritica", new { valor = 33 })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await director.GetAsync($"/api/silos/{s1}/analise")).StatusCode);

        // O Operador não mexe na demonstração, nos gateways nem nos utilizadores.
        var operador = api.Cliente(ApiFabrica.Operador);
        Assert.Equal(HttpStatusCode.Forbidden, (await operador.PostAsJsonAsync($"/api/demo/silos/{s1}/cenario", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await operador.GetAsync($"/api/gateways/{qualquer}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await operador.GetAsync("/api/utilizadores")).StatusCode);

        // O Técnico vê todas as unidades e gere a aquisição, mas não os utilizadores.
        var tecnico = api.Cliente(ApiFabrica.Tecnico);
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.GetAsync("/api/utilizadores")).StatusCode);
        var (_, lobito) = await api.UnidadesAsync();
        Assert.Equal(HttpStatusCode.OK, (await tecnico.GetAsync($"/api/unidades/{lobito}/gateways")).StatusCode);
    }

    [Fact]
    public async Task Administrador_cria_um_utilizador_que_so_ve_a_sua_unidade_e_pode_ser_desactivado()
    {
        var admin = api.Cliente();
        var (_, lobito) = await api.UnidadesAsync();
        var email = $"op.{Guid.NewGuid():N}@lobito-exemplo.ao";

        // Palavra-passe fraca → 400 em português.
        var fraca = await admin.PostAsJsonAsync("/api/utilizadores",
            new { nome = "Operador Lobito", email, perfil = "Operador", palavraPasse = "abc", unidades = new[] { lobito } }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, fraca.StatusCode);
        Assert.Contains("palavra-passe", await fraca.Content.ReadAsStringAsync());

        // Operador sem unidades → 400.
        var semUnidades = await admin.PostAsJsonAsync("/api/utilizadores",
            new { nome = "Operador Lobito", email, perfil = "Operador", palavraPasse = "Lobito!2026", unidades = Array.Empty<Guid>() }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, semUnidades.StatusCode);

        var criado = await admin.PostAsJsonAsync("/api/utilizadores",
            new { nome = "Operador Lobito", email, perfil = "Operador", palavraPasse = "Lobito!2026", unidades = new[] { lobito } }, Json);
        Assert.Equal(HttpStatusCode.Created, criado.StatusCode);
        var utilizador = await criado.Content.ReadFromJsonAsync<UtilizadorItem>(Json);

        var login = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, palavraPasse = "Lobito!2026" });
        var sessao = await login.Content.ReadFromJsonAsync<SessaoItem>(Json);
        Assert.Equal(["Armazém do Lobito"], sessao!.Utilizador.Unidades.Select(u => u.Nome));

        // Desactivado: deixa de conseguir entrar.
        var desactivar = await admin.PutAsJsonAsync($"/api/utilizadores/{utilizador!.Id}",
            new { nome = "Operador Lobito", perfil = "Operador", activo = false, unidades = new[] { lobito } }, Json);
        Assert.Equal(HttpStatusCode.OK, desactivar.StatusCode);
        var depois = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, palavraPasse = "Lobito!2026" });
        Assert.Equal(HttpStatusCode.Unauthorized, depois.StatusCode);
    }

    [Fact]
    public async Task Gateways_continuam_a_usar_a_chave_e_nao_o_token()
    {
        // Um token de pessoa não serve para as rotas do gateway (esquema diferente).
        var resposta = await api.Cliente().GetAsync(ApiGateway.RotaConfiguracao);
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await api.ClienteGateway().GetAsync(ApiGateway.RotaConfiguracao)).StatusCode);
    }
}
