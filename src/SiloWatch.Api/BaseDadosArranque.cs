using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using SiloWatch.Application.Demonstracao;
using SiloWatch.Infrastructure.Identidade;
using SiloWatch.Infrastructure.Persistencia;

namespace SiloWatch.Api;

public static class BaseDadosArranque
{
    /// <summary>
    /// Aplica as migrações e carrega os dados de demonstração, se a configuração o pedir
    /// (BaseDados:AplicarMigracoesNoArranque e BaseDados:CarregarDadosDemonstracao).
    /// A chave do gateway de demonstração vem de Demo:ChaveGateway.
    /// </summary>
    public static async Task PrepararBaseDadosAsync(this WebApplication app)
    {
        var aplicarMigracoes = app.Configuration.GetValue("BaseDados:AplicarMigracoesNoArranque", false);
        var carregarDemo = app.Configuration.GetValue("BaseDados:CarregarDadosDemonstracao", false);
        if (!aplicarMigracoes && !carregarDemo)
            return;

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SiloWatchDbContext>();

        if (aplicarMigracoes)
        {
            if (!db.Database.GetMigrations().Any())
            {
                app.Logger.LogWarning(
                    "Ainda não existem migrações. Cria a primeira com: " +
                    "dotnet ef migrations add Inicial --project src/SiloWatch.Infrastructure " +
                    "--startup-project src/SiloWatch.Api --output-dir Persistencia/Migracoes");
                return;
            }

            await db.Database.MigrateAsync();
            app.Logger.LogInformation("Migrações aplicadas.");
        }

        if (carregarDemo)
        {
            var relogio = scope.ServiceProvider.GetRequiredService<TimeProvider>();
            await DadosDemonstracao.CarregarAsync(db, app.Configuration["Demo:ChaveGateway"], relogio, app.Logger);
            app.Logger.LogInformation("Dados de demonstração verificados.");

            // Semana 4: um utilizador de cada perfil, com a palavra-passe Demo:PalavraPasse.
            var palavraPasse = app.Configuration["Demo:PalavraPasse"];
            if (!string.IsNullOrWhiteSpace(palavraPasse))
            {
                var utilizadores = scope.ServiceProvider.GetRequiredService<UserManager<Utilizador>>();
                await UtilizadoresDemonstracao.CarregarAsync(utilizadores, db, palavraPasse,
                    scope.ServiceProvider.GetRequiredService<TimeProvider>(), app.Logger);
            }
            else
            {
                app.Logger.LogWarning("Sem Demo:PalavraPasse: os utilizadores de demonstração não foram criados.");
            }

            // Semana 3: o motor precisa de 72 h de leituras para calcular velocidades. No primeiro arranque
            // da demonstração, gera esse histórico com o simulador (o mesmo que o gateway usa).
            if (app.Configuration.GetValue("Demo:GerarHistoricoInicial", false))
            {
                var demo = scope.ServiceProvider.GetRequiredService<DemonstracaoService>();
                var geradas = await demo.GerarHistoricoInicialAsync(CancellationToken.None);
                if (geradas > 0)
                    app.Logger.LogInformation("Histórico de demonstração gerado: {Leituras} leituras ({Horas} h).",
                        geradas, DemonstracaoService.HorasHistorico);
            }
        }
    }
}
