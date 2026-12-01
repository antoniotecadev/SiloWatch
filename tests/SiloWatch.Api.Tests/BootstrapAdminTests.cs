using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using SiloWatch.Contracts;

namespace SiloWatch.Api.Tests;

[Collection(ColeccaoApi.Nome)]
public sealed class BootstrapAdminTests(ApiFabrica api)
{
    [Fact]
    public async Task Cria_o_primeiro_administrador_sem_demo_e_ignora_credenciais_em_arranques_seguintes()
    {
        var nomeBase = $"Bootstrap_{Guid.NewGuid():N}";
        var ligacao = await CriarBaseDadosVaziaAsync(api.LigacaoSqlServer, nomeBase);

        try
        {
            using (var primeiraApi = CriarApi(ligacao, "admin@silowatch.local", "Admin Inicial", "Arranque!2026"))
            {
                var cliente = primeiraApi.CreateClient();
                var login = await cliente.PostAsJsonAsync("/api/auth/login",
                    new { email = "admin@silowatch.local", palavraPasse = "Arranque!2026" });
                Assert.Equal(HttpStatusCode.OK, login.StatusCode);

                var sessao = await login.Content.ReadFromJsonAsync<Sessao>(ApiGateway.OpcoesJson);
                cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sessao!.Token);

                var clientes = await cliente.GetFromJsonAsync<List<JsonElement>>("/api/clientes", ApiGateway.OpcoesJson);
                Assert.NotNull(clientes);
                Assert.Empty(clientes);
                Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/api/utilizadores")).StatusCode);
            }

            using (var segundaApi = CriarApi(ligacao, "outro-admin@silowatch.local", "Outro Admin", "Outro!Arranque2026"))
            {
                var cliente = segundaApi.CreateClient();
                var credenciaisNovas = await cliente.PostAsJsonAsync("/api/auth/login",
                    new { email = "outro-admin@silowatch.local", palavraPasse = "Outro!Arranque2026" });
                Assert.Equal(HttpStatusCode.Unauthorized, credenciaisNovas.StatusCode);

                var credenciaisOriginais = await cliente.PostAsJsonAsync("/api/auth/login",
                    new { email = "admin@silowatch.local", palavraPasse = "Arranque!2026" });
                Assert.Equal(HttpStatusCode.OK, credenciaisOriginais.StatusCode);
            }
        }
        finally
        {
            await RemoverBaseDadosAsync(api.LigacaoSqlServer, nomeBase);
        }
    }

    private static WebApplicationFactory<Program> CriarApi(
        string ligacao,
        string email,
        string nome,
        string palavraPasse) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testes");
            builder.UseSetting("ConnectionStrings:SiloWatch", ligacao);
            builder.UseSetting("BaseDados:AplicarMigracoesNoArranque", "true");
            builder.UseSetting("BaseDados:CarregarDadosDemonstracao", "false");
            builder.UseSetting("BootstrapAdmin:Email", email);
            builder.UseSetting("BootstrapAdmin:Nome", nome);
            builder.UseSetting("BootstrapAdmin:PalavraPasse", palavraPasse);
            builder.UseSetting("Jwt:Chave", "chave_jwt_dos_testes_de_integracao_0123456789");
            builder.UseSetting("Meteorologia:Fonte", "Demonstracao");
        });

    private static async Task<string> CriarBaseDadosVaziaAsync(string ligacao, string nomeBase)
    {
        var construtor = new SqlConnectionStringBuilder(ligacao)
        {
            InitialCatalog = "master",
            Pooling = false
        };
        await using var conexao = new SqlConnection(construtor.ConnectionString);
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = $"CREATE DATABASE [{nomeBase}]";
        await comando.ExecuteNonQueryAsync();

        construtor.InitialCatalog = nomeBase;
        return construtor.ConnectionString;
    }

    private static async Task RemoverBaseDadosAsync(string ligacao, string nomeBase)
    {
        var construtor = new SqlConnectionStringBuilder(ligacao)
        {
            InitialCatalog = "master",
            Pooling = false
        };
        await using var conexao = new SqlConnection(construtor.ConnectionString);
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = $"DROP DATABASE [{nomeBase}]";
        await comando.ExecuteNonQueryAsync();
    }

    private sealed record Sessao(string Token);
}
