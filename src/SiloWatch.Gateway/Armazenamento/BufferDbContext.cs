using Microsoft.EntityFrameworkCore;
using SiloWatch.Connectors;

namespace SiloWatch.Gateway.Armazenamento;

/// <summary>
/// Uma leitura recolhida que ainda não chegou ao servidor.
/// As datas guardam-se como milissegundos Unix (long) porque o SQLite não tem um tipo de data:
/// assim ordenar e comparar é rápido e exacto.
/// </summary>
public sealed class LeituraPendente
{
    public long Id { get; set; }
    public Guid SensorId { get; set; }
    public long DataHoraUnixMs { get; set; }
    public double Valor { get; set; }
    public QualidadeLeitura Qualidade { get; set; }
    public long RecolhidaEmUnixMs { get; set; }
}

/// <summary>
/// Base de dados LOCAL do gateway (um ficheiro SQLite). Não tem migrações: o esquema é pequeno e
/// criado com EnsureCreated no arranque. Se um dia mudar, o buffer pode ser apagado depois de vazio.
/// </summary>
public sealed class BufferDbContext(DbContextOptions<BufferDbContext> opcoes) : DbContext(opcoes)
{
    public DbSet<LeituraPendente> Leituras => Set<LeituraPendente>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var b = modelBuilder.Entity<LeituraPendente>();
        b.ToTable("LeiturasPendentes");
        b.HasKey(l => l.Id); // autoincremento: também guarda a ordem de chegada

        // A mesma leitura (sensor + hora) nunca entra duas vezes no buffer.
        b.HasIndex(l => new { l.SensorId, l.DataHoraUnixMs }).IsUnique();

        // Envio por ordem cronológica.
        b.HasIndex(l => l.DataHoraUnixMs);
    }
}
