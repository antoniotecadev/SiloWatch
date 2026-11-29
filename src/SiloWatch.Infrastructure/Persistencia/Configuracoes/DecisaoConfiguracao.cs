using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Infrastructure.Persistencia.Configuracoes;

// Tabelas da semana 5: Lotes, MovimentosLote, LeiturasExteriores e DecisoesArejamento.

internal sealed class LoteConfiguracao : IEntityTypeConfiguration<Lote>
{
    public void Configure(EntityTypeBuilder<Lote> b)
    {
        b.ToTable("Lotes");
        b.HasKey(l => l.Id);
        b.Property(l => l.Id).ValueGeneratedNever();
        b.Property(l => l.ToneladasEntrada).HasPrecision(12, 2);
        b.Property(l => l.ToneladasActuais).HasPrecision(12, 2);
        b.Property(l => l.PrecoToneladaKz).HasPrecision(14, 2);
        b.Property(l => l.Origem).HasMaxLength(200);
        b.Property(l => l.Estado).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(l => new { l.SiloId, l.Estado });

        b.HasMany(l => l.Movimentos)
            .WithOne()
            .HasForeignKey(m => m.LoteId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class MovimentoLoteConfiguracao : IEntityTypeConfiguration<MovimentoLote>
{
    public void Configure(EntityTypeBuilder<MovimentoLote> b)
    {
        b.ToTable("MovimentosLote");
        b.HasKey(m => m.Id);
        b.Property(m => m.Id).ValueGeneratedNever();
        b.Property(m => m.Toneladas).HasPrecision(12, 2);
        b.Property(m => m.Destino).HasMaxLength(200).IsRequired();
    }
}

internal sealed class LeituraExteriorConfiguracao : IEntityTypeConfiguration<LeituraExterior>
{
    public void Configure(EntityTypeBuilder<LeituraExterior> b)
    {
        b.ToTable("LeiturasExteriores");
        b.HasKey(l => new { l.UnidadeId, l.DataHora }); // uma linha por unidade e hora
        b.Property(l => l.DataHora).HasPrecision(0);
        b.Property(l => l.ObtidaEm).HasPrecision(0);
        b.Property(l => l.Fonte).HasMaxLength(100).IsRequired();

        b.HasOne<Unidade>()
            .WithMany()
            .HasForeignKey(l => l.UnidadeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class DecisaoArejamentoConfiguracao : IEntityTypeConfiguration<DecisaoArejamento>
{
    public void Configure(EntityTypeBuilder<DecisaoArejamento> b)
    {
        b.ToTable("DecisoesArejamento");
        b.HasKey(d => d.Id);
        b.Property(d => d.Id).ValueGeneratedNever();
        b.Property(d => d.Estado).HasConversion<string>().HasMaxLength(20);
        b.Property(d => d.RegistadaPor).HasMaxLength(100).IsRequired();
        b.Property(d => d.ExecutadaPor).HasMaxLength(100);
        b.Property(d => d.Nota).HasMaxLength(500);
        b.HasIndex(d => new { d.SiloId, d.RegistadaEm });

        b.HasOne<Silo>()
            .WithMany()
            .HasForeignKey(d => d.SiloId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
