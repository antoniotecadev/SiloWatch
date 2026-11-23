using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Infrastructure.Persistencia;

public sealed class SiloWatchDbContext(DbContextOptions<SiloWatchDbContext> options) : DbContext(options), IAppDbContext
{
    // Semana 1: cadastros
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Unidade> Unidades => Set<Unidade>();
    public DbSet<TipoGrao> TiposGrao => Set<TipoGrao>();
    public DbSet<Silo> Silos => Set<Silo>();
    public DbSet<Cabo> Cabos => Set<Cabo>();
    public DbSet<Sensor> Sensores => Set<Sensor>();
    public DbSet<ParametroSilo> ParametrosSilo => Set<ParametroSilo>();

    // Semana 2: aquisição de dados
    public DbSet<Gateway> Gateways => Set<Gateway>();
    public DbSet<Conector> Conectores => Set<Conector>();
    public DbSet<MapeamentoTag> MapeamentosTag => Set<MapeamentoTag>();
    public DbSet<Leitura> Leituras => Set<Leitura>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SiloWatchDbContext).Assembly);
}
