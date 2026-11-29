using SiloWatch.Api.Autenticacao;
using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Connectors.Simulador;

namespace SiloWatch.Api.Endpoints;

public enum CenarioDemo { Saudavel, PontoQuente, SensorAvariado, MigracaoHumidade }

/// <summary>
/// Endpoints da semana 1 para ver o simulador a funcionar antes de existir o gateway.
/// As leituras ainda não são guardadas: isso chega na semana 2.
/// </summary>
public static class SimuladorEndpoints
{
    private static readonly TimeSpan InicioDoCenario = TimeSpan.FromHours(48);

    public static IEndpointRouteBuilder MapSimulador(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/silos/{siloId:guid}/simulacao").WithTags("Simulador")
            .RequireAuthorization(Politicas.Tecnico);

        // Leitura de todos os sensores do silo neste momento.
        grupo.MapGet("/agora", async (Guid siloId, CenarioDemo? cenario, IAppDbContext db, TimeProvider relogio, CancellationToken ct) =>
        {
            var sensores = await CarregarSensoresAsync(db, siloId, ct);
            if (sensores is null)
                return Results.NotFound();

            var simulador = CriarSimulador(sensores, cenario ?? CenarioDemo.Saudavel, relogio);
            var leituras = await simulador.LerAsync(sensores.Select(s => s.Endereco).ToList(), ct);
            return Results.Ok(leituras);
        });

        // Histórico de um sensor nas últimas N horas (de 10 em 10 minutos).
        grupo.MapGet("/serie", async (Guid siloId, string endereco, int? horas, CenarioDemo? cenario,
            IAppDbContext db, TimeProvider relogio, CancellationToken ct) =>
        {
            var sensores = await CarregarSensoresAsync(db, siloId, ct);
            if (sensores is null)
                return Results.NotFound();

            var simulador = CriarSimulador(sensores, cenario ?? CenarioDemo.Saudavel, relogio);
            var fim = relogio.GetUtcNow();
            var inicio = fim.AddHours(-Math.Clamp(horas ?? 72, 1, 720));
            return Results.Ok(simulador.GerarSerie(endereco, inicio, fim, TimeSpan.FromMinutes(10)));
        });

        return app;
    }

    private static async Task<List<SensorSimulado>?> CarregarSensoresAsync(IAppDbContext db, Guid siloId, CancellationToken ct)
    {
        if (!await db.Silos.AnyAsync(s => s.Id == siloId, ct))
            return null;

        return await db.Cabos.AsNoTracking()
            .Where(c => c.SiloId == siloId)
            .SelectMany(c => c.Sensores.Select(s => new SensorSimulado(s.Endereco, c.Numero, s.Nivel)))
            .ToListAsync(ct);
    }

    /// <summary>
    /// O cenário começa 48 h antes de agora e afecta um sensor a meio do cabo 2,
    /// para que uma série de 72 h mostre primeiro o normal e depois o problema.
    /// </summary>
    private static SimuladorConector CriarSimulador(List<SensorSimulado> sensores, CenarioDemo cenario, TimeProvider relogio)
    {
        var inicio = relogio.GetUtcNow() - InicioDoCenario;
        var cenarios = new List<Cenario>();

        if (sensores.Count > 0 && cenario != CenarioDemo.Saudavel)
        {
            var caboAlvo = Math.Min(2, sensores.Max(s => s.Cabo));
            var nivelDoMeio = (sensores.Max(s => s.Nivel) + 1) / 2;
            var alvo = sensores
                .Where(s => s.Cabo == caboAlvo)
                .OrderBy(s => Math.Abs(s.Nivel - nivelDoMeio))
                .First();

            cenarios.Add(cenario switch
            {
                CenarioDemo.PontoQuente => new CenarioPontoQuente(alvo.Endereco, inicio, VelocidadeGrausDia: 0.8),
                CenarioDemo.SensorAvariado => new CenarioSensorAvariado(alvo.Endereco, inicio, TipoAvaria.ValorParado),
                _ => new CenarioMigracaoHumidade(inicio)
            });
        }

        return new SimuladorConector(new ConfiguracaoSimulador { Sensores = sensores, Cenarios = cenarios }, relogio);
    }
}
