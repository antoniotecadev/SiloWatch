using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using SiloWatch.Contracts;
using Testcontainers.MsSql;

namespace SiloWatch.Api.Tests;

/// <summary>
/// Arranca um SQL Server num contentor e a API em memória apontada para ele.
/// No arranque, a API aplica as migrações e carrega os dados de demonstração (Benguela e Lobito),
/// por isso os testes trabalham sobre os mesmos dados da demonstração.
///
/// Em NestJS seria o Test.createTestingModule(...).createNestApplication() com supertest,
/// mas com uma base de dados real em vez de mocks.
/// </summary>
public sealed class ApiFabrica : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string ChaveDemo = "swg_teste_integracao_0123456789_abcdefgh";

    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public async Task InitializeAsync()
    {
        await _sql.StartAsync();
        _ = Server; // força o arranque da API (migrações + dados de demonstração) uma só vez
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _sql.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testes");
        builder.UseSetting("ConnectionStrings:SiloWatch", _sql.GetConnectionString());
        builder.UseSetting("BaseDados:AplicarMigracoesNoArranque", "true");
        builder.UseSetting("BaseDados:CarregarDadosDemonstracao", "true");
        builder.UseSetting("Demo:ChaveGateway", ChaveDemo);
    }

    /// <summary>Cliente HTTP "como um gateway": já leva a chave no cabeçalho.</summary>
    public HttpClient ClienteGateway(string chave = ChaveDemo)
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Add(ApiGateway.CabecalhoChave, chave);
        return cliente;
    }

    // ---------- Atalhos para encontrar Ids nos dados de demonstração ----------

    public async Task<(Guid Benguela, Guid Lobito)> UnidadesAsync()
    {
        var http = CreateClient();
        var clientes = await http.GetFromJsonAsync<List<Item>>("/api/clientes", ApiGateway.OpcoesJson);
        var unidades = await http.GetFromJsonAsync<List<Item>>($"/api/clientes/{clientes![0].Id}/unidades", ApiGateway.OpcoesJson);
        return (unidades!.Single(u => u.Nome == "Moagem de Benguela").Id, unidades!.Single(u => u.Nome == "Armazém do Lobito").Id);
    }

    /// <summary>Ids dos sensores de um silo, por ordem de cabo e nível.</summary>
    public async Task<List<Guid>> SensoresAsync(Guid unidadeId, string codigoSilo)
    {
        var http = CreateClient();
        var silos = await http.GetFromJsonAsync<List<SiloItem>>($"/api/unidades/{unidadeId}/silos", ApiGateway.OpcoesJson);
        var silo = await http.GetFromJsonAsync<SiloDetalhe>($"/api/silos/{silos!.Single(s => s.Codigo == codigoSilo).Id}", ApiGateway.OpcoesJson);
        return silo!.Cabos.SelectMany(c => c.Sensores).Select(s => s.Id).ToList();
    }

    public sealed record Item(Guid Id, string Nome);
    public sealed record SiloItem(Guid Id, string Codigo);
    public sealed record SensorItem(Guid Id, string Endereco);
    public sealed record CaboItem(int Numero, List<SensorItem> Sensores);
    public sealed record SiloDetalhe(Guid Id, string Codigo, List<CaboItem> Cabos);
}

[CollectionDefinition(Nome)]
public sealed class ColeccaoApi : ICollectionFixture<ApiFabrica>
{
    // Todas as classes desta colecção partilham o mesmo contentor (arrancar o SQL Server demora ~15 s).
    public const string Nome = "API com SQL Server";
}
