using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Infrastructure.Persistencia;

/// <summary>
/// Apaga e volta a inserir um período de leituras numa só transacção, com SqlBulkCopy:
/// 100 000 linhas em 1 ou 2 segundos, em vez de milhares de INSERT pelo EF Core.
/// </summary>
internal sealed class GravadorLeiturasSqlServer(SiloWatchDbContext db) : IGravadorLeituras
{
    public async Task SubstituirAsync(IReadOnlyCollection<Guid> sensores, DateTimeOffset desde, DateTimeOffset ate,
        IReadOnlyList<Leitura> leituras, CancellationToken ct)
    {
        await using var ligacao = new SqlConnection(db.Database.GetConnectionString());
        await ligacao.OpenAsync(ct);
        await using var transaccao = (SqlTransaction)await ligacao.BeginTransactionAsync(ct);

        // 1. Apagar o período, sensor a sensor (usa a chave primária (SensorId, DataHora): é rápido).
        await using (var apagar = ligacao.CreateCommand())
        {
            apagar.Transaction = transaccao;
            apagar.CommandText = "DELETE FROM Leituras WHERE SensorId = @sensor AND DataHora >= @desde AND DataHora <= @ate";
            var pSensor = apagar.Parameters.Add("@sensor", SqlDbType.UniqueIdentifier);
            apagar.Parameters.Add("@desde", SqlDbType.DateTimeOffset).Value = desde;
            apagar.Parameters.Add("@ate", SqlDbType.DateTimeOffset).Value = ate;
            foreach (var sensor in sensores)
            {
                pSensor.Value = sensor;
                await apagar.ExecuteNonQueryAsync(ct);
            }
        }

        // 2. Inserir tudo de uma vez. As colunas têm de bater certo com a tabela Leituras.
        var tabela = new DataTable();
        tabela.Columns.Add("SensorId", typeof(Guid));
        tabela.Columns.Add("DataHora", typeof(DateTimeOffset));
        tabela.Columns.Add("Valor", typeof(double));
        tabela.Columns.Add("Qualidade", typeof(byte));
        foreach (var l in leituras)
            tabela.Rows.Add(l.SensorId, l.DataHora, l.Valor, (byte)l.Qualidade);

        using var copia = new SqlBulkCopy(ligacao, SqlBulkCopyOptions.CheckConstraints, transaccao)
        {
            DestinationTableName = "Leituras",
            BatchSize = 10_000,
            BulkCopyTimeout = 120
        };
        foreach (DataColumn coluna in tabela.Columns)
            copia.ColumnMappings.Add(coluna.ColumnName, coluna.ColumnName);
        await copia.WriteToServerAsync(tabela, ct);

        await transaccao.CommitAsync(ct);
    }
}
