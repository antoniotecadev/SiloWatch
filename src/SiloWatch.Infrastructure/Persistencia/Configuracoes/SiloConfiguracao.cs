using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Infrastructure.Persistencia.Configuracoes;

internal sealed class SiloConfiguracao : IEntityTypeConfiguration<Silo>
{
    public void Configure(EntityTypeBuilder<Silo> b)
    {
        b.ToTable("Silos");
        b.HasKey(s => s.Id);
        b.Property(s => s.Id).ValueGeneratedNever();
        b.Property(s => s.Codigo).HasMaxLength(50).IsRequired();
        b.Property(s => s.CapacidadeToneladas).HasPrecision(12, 2);
        b.Property(s => s.Tipo).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(s => new { s.UnidadeId, s.Codigo }).IsUnique();
        b.Ignore(s => s.TotalSensores);
        // Semana 5: valores calculados a partir dos lotes (não são colunas).
        b.Ignore(s => s.StockToneladas);
        b.Ignore(s => s.CapacidadeLivreToneladas);
        b.Ignore(s => s.PrecoMedioToneladaKz);
        b.Ignore(s => s.HumidadeEntradaMedia);
        b.Ignore(s => s.DataEntradaMaisAntiga);

        b.HasMany(s => s.Lotes)
            .WithOne()
            .HasForeignKey(l => l.SiloId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(s => s.TipoGrao)
            .WithMany()
            .HasForeignKey(s => s.TipoGraoId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasMany(s => s.Cabos)
            .WithOne()
            .HasForeignKey(c => c.SiloId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasMany(s => s.Parametros)
            .WithOne()
            .HasForeignKey(p => p.SiloId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class CaboConfiguracao : IEntityTypeConfiguration<Cabo>
{
    public void Configure(EntityTypeBuilder<Cabo> b)
    {
        b.ToTable("Cabos");
        b.HasKey(c => c.Id);
        b.Property(c => c.Id).ValueGeneratedNever();
        b.HasIndex(c => new { c.SiloId, c.Numero }).IsUnique();

        b.HasMany(c => c.Sensores)
            .WithOne()
            .HasForeignKey(s => s.CaboId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SensorConfiguracao : IEntityTypeConfiguration<Sensor>
{
    public void Configure(EntityTypeBuilder<Sensor> b)
    {
        b.ToTable("Sensores");
        b.HasKey(s => s.Id);
        b.Property(s => s.Id).ValueGeneratedNever();
        b.Property(s => s.Endereco).HasMaxLength(120).IsRequired();
        b.Property(s => s.Tipo).HasConversion<string>().HasMaxLength(20);
        b.Property(s => s.Estado).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(s => new { s.CaboId, s.Nivel }).IsUnique();
    }
}

internal sealed class ParametroSiloConfiguracao : IEntityTypeConfiguration<ParametroSilo>
{
    public void Configure(EntityTypeBuilder<ParametroSilo> b)
    {
        b.ToTable("ParametrosSilo");
        b.HasKey(p => new { p.SiloId, p.Chave });
        b.Property(p => p.Chave).HasMaxLength(64);
    }
}
