using Microsoft.EntityFrameworkCore;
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
        }
    }
}
