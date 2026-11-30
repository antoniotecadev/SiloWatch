using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Domain.Entidades;
using SiloWatch.Infrastructure.Identidade;

namespace SiloWatch.Infrastructure.Persistencia;

/// <summary>
/// A base de dados central. Desde a semana 4 herda de IdentityDbContext, que acrescenta as tabelas do
/// ASP.NET Core Identity (AspNetUsers, AspNetRoles, ...). Os Id dos utilizadores são Guid, como no resto.
/// </summary>
public sealed class SiloWatchDbContext(DbContextOptions<SiloWatchDbContext> options)
    : IdentityDbContext<Utilizador, IdentityRole<Guid>, Guid>(options), IAppDbContext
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

    // Semana 3: motor de análise e alertas
    public DbSet<AnaliseSilo> AnalisesSilo => Set<AnaliseSilo>();
    public DbSet<Alerta> Alertas => Set<Alerta>();
    public DbSet<Notificacao> Notificacoes => Set<Notificacao>();

    // Semana 4: utilizadores (o DbSet Users vem do IdentityDbContext)
    public DbSet<UtilizadorUnidade> UtilizadoresUnidades => Set<UtilizadorUnidade>();

    // Semana 5: lotes, meteorologia e arejamento
    public DbSet<Lote> Lotes => Set<Lote>();
    public DbSet<MovimentoLote> MovimentosLote => Set<MovimentoLote>();
    public DbSet<LeituraExterior> LeiturasExteriores => Set<LeituraExterior>();
    public DbSet<DecisaoArejamento> DecisoesArejamento => Set<DecisaoArejamento>();

    // Semana 6: auditoria (RF-36), preenchida pelo AuditoriaInterceptor
    public DbSet<RegistoAuditoria> RegistosAuditoria => Set<RegistoAuditoria>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder); // tabelas do Identity
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SiloWatchDbContext).Assembly);
    }
}
