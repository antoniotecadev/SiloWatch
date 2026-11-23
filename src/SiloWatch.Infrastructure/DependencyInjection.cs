using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Infrastructure.Persistencia;

namespace SiloWatch.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<SiloWatchDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<SiloWatchDbContext>());
        return services;
    }
}
