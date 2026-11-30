using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Application.Notificacoes;
using SiloWatch.Application.Utilizadores;
using SiloWatch.Infrastructure.Identidade;
using SiloWatch.Infrastructure.Notificacoes;
using SiloWatch.Infrastructure.Persistencia;

namespace SiloWatch.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        // Semana 6: o AuditoriaInterceptor regista as alterações de configuração em cada gravação (RF-36).
        services.AddScoped<AuditoriaInterceptor>();
        services.AddDbContext<SiloWatchDbContext>((sp, options) => options
            .AddInterceptors(sp.GetRequiredService<AuditoriaInterceptor>())
            .UseSqlServer(connectionString, sql => sql
                .EnableRetryOnFailure()
                // Um Include de várias colecções (ex.: silo + cabos + sensores + parâmetros) vira várias
                // consultas pequenas em vez de uma enorme com linhas repetidas.
                .UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<SiloWatchDbContext>());
        services.AddScoped<IGravadorLeituras, GravadorLeiturasSqlServer>();

        // Semana 3: canais de notificação (RF-21). A NotificacaoService recebe todos (IEnumerable<ICanalNotificacao>).
        // As opções do email (secção "Email") são lidas no Program.cs da API.
        services.AddSingleton<ICanalNotificacao, CanalEmail>();
        services.AddSingleton<ICanalNotificacao, CanalSmsSimulado>();
        services.AddSingleton<ICanalNotificacao, CanalWhatsAppSimulado>();

        // Semana 4: utilizadores com o ASP.NET Core Identity (RF-34, RNF-04).
        // AddIdentityCore: só o essencial (utilizadores, hash, bloqueio), sem páginas nem cookies, porque
        // a API usa JWT e o ecrã é o Next.js.
        services.AddIdentityCore<Utilizador>(o =>
            {
                o.User.RequireUniqueEmail = true;
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = true;
                o.Password.RequireUppercase = true;
                o.Password.RequireLowercase = true;
                o.Password.RequireNonAlphanumeric = true;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                o.Lockout.AllowedForNewUsers = true;
            })
            .AddEntityFrameworkStores<SiloWatchDbContext>()
            .AddErrorDescriber<DescritorErrosPortugues>();
        services.AddScoped<GestaoUtilizadores>();
        services.AddScoped<IGestaoUtilizadores>(sp => sp.GetRequiredService<GestaoUtilizadores>());
        services.AddScoped<IDirectorioUtilizadores>(sp => sp.GetRequiredService<GestaoUtilizadores>());

        // Semana 6: relatório semanal em PDF (RF-32), com a QuestPDF.
        services.AddSingleton<SiloWatch.Application.Relatorios.IGeradorRelatorioPdf, Relatorios.RelatorioPdf>();
        return services;
    }
}
