using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Infrastructure.Persistencia.Configuracoes;

// Tabelas da semana 3: AnalisesSilo, Alertas e Notificacoes.

internal sealed class AnaliseSiloConfiguracao : IEntityTypeConfiguration<AnaliseSilo>
{
    public void Configure(EntityTypeBuilder<AnaliseSilo> b)
    {
        b.ToTable("AnalisesSilo");

        // Uma linha por silo (o último resultado do motor): a chave é o próprio SiloId.
        b.HasKey(a => a.SiloId);
        b.Property(a => a.Estado).HasConversion<string>().HasMaxLength(20);
        b.Property(a => a.SensoresJson).IsRequired(); // nvarchar(max)
        b.Property(a => a.StockToneladas).HasPrecision(12, 2);
        b.Property(a => a.ToneladasRisco).HasPrecision(12, 1);
        b.Property(a => a.ValorRiscoKz).HasPrecision(18, 0);
        b.Property(a => a.PrecoMedioToneladaKz).HasPrecision(14, 0);
        b.Property(a => a.Problema).HasMaxLength(300);

        b.HasOne<Silo>()
            .WithOne()
            .HasForeignKey<AnaliseSilo>(a => a.SiloId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AlertaConfiguracao : IEntityTypeConfiguration<Alerta>
{
    public void Configure(EntityTypeBuilder<Alerta> b)
    {
        b.ToTable("Alertas");
        b.HasKey(a => a.Id);
        b.Property(a => a.Id).ValueGeneratedNever();
        b.Property(a => a.Sensor).HasMaxLength(120).IsRequired();
        b.Property(a => a.Regra).HasConversion<string>().HasMaxLength(30);
        b.Property(a => a.Categoria).HasConversion<string>().HasMaxLength(20);
        b.Property(a => a.Severidade).HasConversion<string>().HasMaxLength(20);
        b.Property(a => a.SeveridadeNotificada).HasConversion<string>().HasMaxLength(20);
        b.Property(a => a.Estado).HasConversion<string>().HasMaxLength(20);
        b.Property(a => a.Accao).HasConversion<string>().HasMaxLength(20);
        // Semana 6 (RN-11). Valor por omissão "Nenhum": os alertas que já existiam ficam legíveis.
        b.Property(a => a.NivelEscalonamento).HasConversion<string>().HasMaxLength(20).HasDefaultValue(NivelEscalonamento.Nenhum);
        b.Property(a => a.Mensagem).HasMaxLength(1000).IsRequired();
        b.Property(a => a.ReconhecidoPor).HasMaxLength(100);
        b.Property(a => a.TratamentoPor).HasMaxLength(100);
        b.Property(a => a.ResolvidoPor).HasMaxLength(100);
        b.Property(a => a.AccaoDescricao).HasMaxLength(500);
        b.Ignore(a => a.Aberto);
        b.Ignore(a => a.PrecisaNotificacao);

        // A consulta mais comum: alertas abertos de um silo.
        b.HasIndex(a => new { a.SiloId, a.Estado });

        // RN-10 garantido também pela base de dados: no máximo um alerta aberto por sensor e regra.
        b.HasIndex(a => new { a.SensorId, a.Regra })
            .IsUnique()
            .HasFilter("[Estado] <> 'Resolvido'");

        b.HasOne<Silo>()
            .WithMany()
            .HasForeignKey(a => a.SiloId)
            .OnDelete(DeleteBehavior.Cascade);

        // NoAction: o SQL Server não aceita dois caminhos de cascata (Silo → Alertas e Silo → Cabos → Sensores → Alertas).
        b.HasOne<Sensor>()
            .WithMany()
            .HasForeignKey(a => a.SensorId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

internal sealed class NotificacaoConfiguracao : IEntityTypeConfiguration<Notificacao>
{
    public void Configure(EntityTypeBuilder<Notificacao> b)
    {
        b.ToTable("Notificacoes");
        b.HasKey(n => n.Id);
        b.Property(n => n.Id).ValueGeneratedNever();
        b.Property(n => n.Canal).HasMaxLength(20).IsRequired();
        b.Property(n => n.Destino).HasMaxLength(200).IsRequired();
        b.Property(n => n.Assunto).HasMaxLength(300).IsRequired();
        b.Property(n => n.Estado).HasConversion<string>().HasMaxLength(20);
        b.Property(n => n.Erro).HasMaxLength(1000);
        b.HasIndex(n => n.AlertaId);

        b.HasOne<Alerta>()
            .WithMany()
            .HasForeignKey(n => n.AlertaId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
