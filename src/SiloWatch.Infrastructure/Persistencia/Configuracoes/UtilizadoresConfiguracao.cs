using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SiloWatch.Domain.Entidades;
using SiloWatch.Infrastructure.Identidade;

namespace SiloWatch.Infrastructure.Persistencia.Configuracoes;

// Semana 4: colunas extra do utilizador e a tabela de unidades por utilizador.

internal sealed class UtilizadorConfiguracao : IEntityTypeConfiguration<Utilizador>
{
    public void Configure(EntityTypeBuilder<Utilizador> b)
    {
        b.Property(u => u.Nome).HasMaxLength(100).IsRequired();
        b.Property(u => u.Perfil).HasConversion<string>().HasMaxLength(20);
    }
}

internal sealed class UtilizadorUnidadeConfiguracao : IEntityTypeConfiguration<UtilizadorUnidade>
{
    public void Configure(EntityTypeBuilder<UtilizadorUnidade> b)
    {
        b.ToTable("UtilizadoresUnidades");
        b.HasKey(x => new { x.UtilizadorId, x.UnidadeId });

        b.HasOne<Utilizador>()
            .WithMany()
            .HasForeignKey(x => x.UtilizadorId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne<Unidade>()
            .WithMany()
            .HasForeignKey(x => x.UnidadeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
