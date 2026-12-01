using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using SiloWatch.Application.Demonstracao;
using SiloWatch.Domain.Entidades;
using SiloWatch.Infrastructure.Identidade;
using SiloWatch.Infrastructure.Persistencia;

namespace SiloWatch.Api;

public static class BaseDadosArranque
{
    /// <summary>
    /// Aplica as migrações, carrega os dados de demonstração ou cria o primeiro administrador
    /// quando a configuração o pedir. A chave do gateway de demonstração vem de Demo:ChaveGateway.
    /// </summary>
    public static async Task PrepararBaseDadosAsync(this WebApplication app)
    {
        var aplicarMigracoes = app.Configuration.GetValue("BaseDados:AplicarMigracoesNoArranque", false);
        var carregarDemo = app.Configuration.GetValue("BaseDados:CarregarDadosDemonstracao", false);
        var bootstrap = app.Configuration.GetSection("BootstrapAdmin");
        var emailAdmin = bootstrap["Email"];
        var nomeAdmin = bootstrap["Nome"];
        var palavraPasseAdmin = bootstrap["PalavraPasse"];
        var temConfiguracaoBootstrap = new[] { emailAdmin, nomeAdmin, palavraPasseAdmin }
            .Any(valor => !string.IsNullOrWhiteSpace(valor));
        if (!aplicarMigracoes && !carregarDemo && !temConfiguracaoBootstrap)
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

        await CriarAdministradorInicialAsync(
            app, db, scope.ServiceProvider, emailAdmin, nomeAdmin, palavraPasseAdmin);
    }

    private static async Task CriarAdministradorInicialAsync(
        WebApplication app,
        SiloWatchDbContext db,
        IServiceProvider servicos,
        string? email,
        string? nome,
        string? palavraPasse)
    {
        var estrategia = db.Database.CreateExecutionStrategy();
        await estrategia.ExecuteAsync(async () =>
        {
            await using var transacao = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            if (await db.Users.AnyAsync())
            {
                await transacao.CommitAsync();
                return;
            }

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(nome) || string.IsNullOrWhiteSpace(palavraPasse))
            {
                throw new InvalidOperationException(
                    "A base de dados não tem utilizadores. Defina BootstrapAdmin:Email, BootstrapAdmin:Nome e " +
                    "BootstrapAdmin:PalavraPasse para criar o primeiro administrador, ou ative os dados de demonstração.");
            }

            var relogio = servicos.GetRequiredService<TimeProvider>();
            var utilizador = new Utilizador
            {
                Id = Guid.NewGuid(),
                UserName = email.Trim(),
                Email = email.Trim(),
                EmailConfirmed = true,
                Nome = nome.Trim(),
                Perfil = PerfilUtilizador.Administrador,
                Activo = true,
                CriadoEm = relogio.GetUtcNow()
            };

            var gestor = servicos.GetRequiredService<UserManager<Utilizador>>();
            var resultado = await gestor.CreateAsync(utilizador, palavraPasse);
            if (!resultado.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Não foi possível criar o primeiro administrador: {string.Join("; ", resultado.Errors.Select(e => e.Description))}");
            }

            await transacao.CommitAsync();
            app.Logger.LogInformation(
                "Administrador inicial criado. Remova BootstrapAdmin:PalavraPasse da configuração após o primeiro arranque.");
        });
    }
}
