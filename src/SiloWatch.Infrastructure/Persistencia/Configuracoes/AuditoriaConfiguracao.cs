using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Infrastructure.Persistencia.Configuracoes;

// Semana 6: registo de auditoria (RF-36). Só se acrescentam linhas.

internal sealed class RegistoAuditoriaConfiguracao : IEntityTypeConfiguration<RegistoAuditoria>
{
    public void Configure(EntityTypeBuilder<RegistoAuditoria> b)
    {
        b.ToTable("RegistosAuditoria");
        b.HasKey(r => r.Id);
        b.Property(r => r.Id).ValueGeneratedNever();
        b.Property(r => r.Utilizador).HasMaxLength(100).IsRequired();
        b.Property(r => r.Perfil).HasMaxLength(20);
        b.Property(r => r.Entidade).HasMaxLength(50).IsRequired();
        b.Property(r => r.EntidadeId).HasMaxLength(100).IsRequired();
        b.Property(r => r.Alvo).HasMaxLength(200).IsRequired();
        b.Property(r => r.Accao).HasConversion<string>().HasMaxLength(20);
        b.Property(r => r.Campo).HasMaxLength(100);
        b.Property(r => r.ValorAnterior).HasMaxLength(RegistoAuditoria.TamanhoMaximoValor);
        b.Property(r => r.ValorNovo).HasMaxLength(RegistoAuditoria.TamanhoMaximoValor);

        // As consultas mais comuns: o mais recente primeiro, e o histórico de um silo.
        b.HasIndex(r => r.DataHora);
        b.HasIndex(r => new { r.SiloId, r.DataHora });
        // Sem chaves estrangeiras de propósito: o registo sobrevive mesmo que o silo ou o utilizador sejam apagados.
    }
}
