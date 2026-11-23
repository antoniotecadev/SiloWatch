using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Infrastructure.Persistencia;

public sealed class SiloWatchDbContext(DbContextOptions<SiloWatchDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Unidade> Unidades => Set<Unidade>();
    public DbSet<TipoGrao> TiposGrao => Set<TipoGrao>();
    public DbSet<Silo> Silos => Set<Silo>();
    public DbSet<Cabo> Cabos => Set<Cabo>();
    public DbSet<Sensor> Sensores => Set<Sensor>();
    public DbSet<ParametroSilo> ParametrosSilo => Set<ParametroSilo>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SiloWatchDbContext).Assembly);
}
