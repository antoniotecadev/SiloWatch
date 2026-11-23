using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Infrastructure.Persistencia.Configuracoes;

// Tabelas da semana 2: Gateways, Conectores, MapeamentosTag e Leituras.

internal sealed class GatewayConfiguracao : IEntityTypeConfiguration<Gateway>
{
    public void Configure(EntityTypeBuilder<Gateway> b)
    {
        b.ToTable("Gateways");
        b.HasKey(g => g.Id);
        b.Property(g => g.Id).ValueGeneratedNever();
        b.Property(g => g.Nome).HasMaxLength(100).IsRequired();

        // SHA-256 em hexadecimal = sempre 64 caracteres. Índice único: é por aqui que a API
        // encontra o gateway em cada pedido.
        b.Property(g => g.ChaveApiHash).HasMaxLength(64).IsFixedLength().IsUnicode(false).IsRequired();
        b.HasIndex(g => g.ChaveApiHash).IsUnique();

        b.HasOne(g => g.Unidade)
            .WithMany()
            .HasForeignKey(g => g.UnidadeId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasMany(g => g.Conectores)
            .WithOne()
            .HasForeignKey(c => c.GatewayId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ConectorConfiguracao : IEntityTypeConfiguration<Conector>
{
    public void Configure(EntityTypeBuilder<Conector> b)
    {
        b.ToTable("Conectores");
        b.HasKey(c => c.Id);
        b.Property(c => c.Id).ValueGeneratedNever();
        b.Property(c => c.Nome).HasMaxLength(100).IsRequired();
        b.Property(c => c.Tipo).HasConversion<string>().HasMaxLength(20);
        b.Property(c => c.ConfiguracaoJson).IsRequired(); // nvarchar(max): o JSON pode crescer
        b.HasIndex(c => new { c.GatewayId, c.Nome }).IsUnique();

        b.HasMany(c => c.Mapeamentos)
            .WithOne()
            .HasForeignKey(m => m.ConectorId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class MapeamentoTagConfiguracao : IEntityTypeConfiguration<MapeamentoTag>
{
    public void Configure(EntityTypeBuilder<MapeamentoTag> b)
    {
        b.ToTable("MapeamentosTag");

        // Chave = SensorId: um sensor só pode estar mapeado num sítio.
        b.HasKey(m => m.SensorId);
        b.Property(m => m.Endereco).HasMaxLength(200).IsRequired();

        // No mesmo conector, dois sensores não podem apontar para o mesmo endereço.
        b.HasIndex(m => new { m.ConectorId, m.Endereco }).IsUnique();

        b.HasOne<Sensor>()
            .WithOne()
            .HasForeignKey<MapeamentoTag>(m => m.SensorId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class LeituraConfiguracao : IEntityTypeConfiguration<Leitura>
{
    public void Configure(EntityTypeBuilder<Leitura> b)
    {
        b.ToTable("Leituras");

        // Chave composta e "clustered": as linhas ficam fisicamente ordenadas por sensor e depois por hora.
        // Isto torna rápidas as duas consultas mais comuns: "série de um sensor num período" e
        // "última leitura de um sensor". E garante que (sensor, hora) nunca se repete (RNF-07).
        b.HasKey(l => new { l.SensorId, l.DataHora });

        // datetimeoffset(0): precisão ao segundo, 8 bytes por linha (em vez de 10 com a precisão máxima).
        b.Property(l => l.DataHora).HasPrecision(0);

        // A qualidade guarda-se como número (tinyint, 1 byte) e não como texto: numa tabela com
        // milhões de linhas, "Duvidosa" em texto custaria 16 bytes por linha.
        b.Property(l => l.Qualidade).HasConversion<byte>();

        // Restrict: apagar um sensor com histórico tem de ser uma decisão explícita, nunca um efeito
        // secundário de apagar um silo. Sem navegação no Sensor para não carregar milhões de leituras por engano.
        b.HasOne<Sensor>()
            .WithMany()
            .HasForeignKey(l => l.SensorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
