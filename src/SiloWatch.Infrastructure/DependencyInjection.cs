using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Application.Notificacoes;
using SiloWatch.Infrastructure.Notificacoes;
using SiloWatch.Infrastructure.Persistencia;

namespace SiloWatch.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<SiloWatchDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql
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
        return services;
    }
}
