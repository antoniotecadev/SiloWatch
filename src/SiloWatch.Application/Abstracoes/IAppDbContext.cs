using Microsoft.EntityFrameworkCore;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Abstracoes;

/// <summary>
/// O que a aplicação precisa da base de dados. A implementação (SQL Server) vive na Infrastructure,
/// por isso a Application não sabe que base de dados está por baixo.
/// </summary>
public interface IAppDbContext
{
    DbSet<Cliente> Clientes { get; }
    DbSet<Unidade> Unidades { get; }
    DbSet<TipoGrao> TiposGrao { get; }
    DbSet<Silo> Silos { get; }
    DbSet<Cabo> Cabos { get; }
    DbSet<Sensor> Sensores { get; }
    DbSet<ParametroSilo> ParametrosSilo { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
