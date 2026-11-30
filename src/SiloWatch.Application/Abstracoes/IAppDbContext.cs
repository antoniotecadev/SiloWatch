using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Abstracoes;

/// <summary>
/// O que a aplicação precisa da base de dados. A implementação (SQL Server) vive na Infrastructure,
/// por isso a Application não sabe que base de dados está por baixo.
/// </summary>
public interface IAppDbContext
{
    // Semana 1: cadastros
    DbSet<Cliente> Clientes { get; }
    DbSet<Unidade> Unidades { get; }
    DbSet<TipoGrao> TiposGrao { get; }
    DbSet<Silo> Silos { get; }
    DbSet<Cabo> Cabos { get; }
    DbSet<Sensor> Sensores { get; }
    DbSet<ParametroSilo> ParametrosSilo { get; }

    // Semana 2: aquisição de dados
    DbSet<Gateway> Gateways { get; }
    DbSet<Conector> Conectores { get; }
    DbSet<MapeamentoTag> MapeamentosTag { get; }
    DbSet<Leitura> Leituras { get; }

    // Semana 3: motor de análise e alertas
    DbSet<AnaliseSilo> AnalisesSilo { get; }
    DbSet<Alerta> Alertas { get; }
    DbSet<Notificacao> Notificacoes { get; }

    // Semana 4: que unidades cada utilizador vê (os utilizadores estão no Identity, na Infrastructure)
    DbSet<UtilizadorUnidade> UtilizadoresUnidades { get; }

    // Semana 5: lotes, meteorologia e arejamento
    DbSet<Lote> Lotes { get; }
    DbSet<MovimentoLote> MovimentosLote { get; }
    DbSet<LeituraExterior> LeiturasExteriores { get; }
    DbSet<DecisaoArejamento> DecisoesArejamento { get; }

    // Semana 6: auditoria (RF-36). As linhas são escritas automaticamente na Infrastructure.
    DbSet<RegistoAuditoria> RegistosAuditoria { get; }

    /// <summary>Para transacções explícitas (ex.: mover mapeamentos de um conector para outro).</summary>
    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
