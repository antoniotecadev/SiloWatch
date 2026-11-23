using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Infrastructure.Persistencia.Configuracoes;

// Nota: os Id são gerados no domínio (Guid.NewGuid), por isso usamos ValueGeneratedNever.
// Assim o EF sabe que um objecto novo, encontrado numa colecção, deve ser inserido.

internal sealed class ClienteConfiguracao : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> b)
    {
        b.ToTable("Clientes");
        b.HasKey(c => c.Id);
        b.Property(c => c.Id).ValueGeneratedNever();
        b.Property(c => c.Nome).HasMaxLength(200).IsRequired();
        b.Property(c => c.Nif).HasMaxLength(20);
        b.Property(c => c.Contacto).HasMaxLength(200);

        b.HasMany(c => c.Unidades)
            .WithOne(u => u.Cliente)
            .HasForeignKey(u => u.ClienteId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class UnidadeConfiguracao : IEntityTypeConfiguration<Unidade>
{
    public void Configure(EntityTypeBuilder<Unidade> b)
    {
        b.ToTable("Unidades");
        b.HasKey(u => u.Id);
        b.Property(u => u.Id).ValueGeneratedNever();
        b.Property(u => u.Nome).HasMaxLength(200).IsRequired();
        b.Property(u => u.Localidade).HasMaxLength(200);
        b.Property(u => u.FusoHorario).HasMaxLength(64);

        b.HasMany(u => u.Silos)
            .WithOne(s => s.Unidade)
            .HasForeignKey(s => s.UnidadeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TipoGraoConfiguracao : IEntityTypeConfiguration<TipoGrao>
{
    public void Configure(EntityTypeBuilder<TipoGrao> b)
    {
        b.ToTable("TiposGrao");
        b.HasKey(t => t.Id);
        b.Property(t => t.Id).ValueGeneratedNever();
        b.Property(t => t.Nome).HasMaxLength(100).IsRequired();
        b.HasIndex(t => t.Nome).IsUnique();

        // Os parâmetros ficam numa coluna JSON: acrescentar um parâmetro não obriga a mudar tabelas.
        b.OwnsOne(t => t.Parametros, p => p.ToJson());
    }
}
