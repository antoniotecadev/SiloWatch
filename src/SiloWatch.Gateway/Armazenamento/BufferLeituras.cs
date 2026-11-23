using Microsoft.EntityFrameworkCore;
using SiloWatch.Contracts;

namespace SiloWatch.Gateway.Armazenamento;

/// <summary>
/// O "store" do store and forward (RF-08, RNF-06): as leituras ficam aqui até a API confirmar que as recebeu.
///
/// Usa IDbContextFactory e cria um DbContext curto por operação. Porquê? Os workers vivem enquanto o
/// processo viver (singletons) e um DbContext não deve viver tanto nem ser partilhado entre tarefas.
/// </summary>
public sealed class BufferLeituras(IDbContextFactory<BufferDbContext> fabrica, TimeProvider relogio)
{
    /// <summary>Cria o ficheiro e a tabela, se ainda não existirem. Chamar uma vez no arranque.</summary>
    public async Task InicializarAsync(CancellationToken ct = default)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        await db.Database.EnsureCreatedAsync(ct);

        // WAL: escritas e leituras ao mesmo tempo sem bloqueios, e mais resistente a cortes de energia.
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", ct);
    }

    /// <summary>Guarda leituras novas. As que já estão no buffer (mesmo sensor e hora) são ignoradas.</summary>
    /// <returns>Quantas foram realmente acrescentadas.</returns>
    public async Task<int> GuardarAsync(IReadOnlyCollection<LeituraEnvio> leituras, CancellationToken ct = default)
    {
        if (leituras.Count == 0)
            return 0;

        var agora = relogio.GetUtcNow().ToUnixTimeMilliseconds();
        var novas = leituras
            .Select(l => new LeituraPendente
            {
                SensorId = l.SensorId,
                DataHoraUnixMs = l.DataHora.ToUnixTimeMilliseconds(),
                Valor = l.Valor,
                Qualidade = l.Qualidade,
                RecolhidaEmUnixMs = agora
            })
            .DistinctBy(l => (l.SensorId, l.DataHoraUnixMs))
            .ToList();

        await using var db = await fabrica.CreateDbContextAsync(ct);

        var ids = novas.Select(l => l.SensorId).Distinct().ToList();
        var min = novas.Min(l => l.DataHoraUnixMs);
        var max = novas.Max(l => l.DataHoraUnixMs);
        var existentes = (await db.Leituras
                .Where(l => ids.Contains(l.SensorId) && l.DataHoraUnixMs >= min && l.DataHoraUnixMs <= max)
                .Select(l => new { l.SensorId, l.DataHoraUnixMs })
                .ToListAsync(ct))
            .Select(e => (e.SensorId, e.DataHoraUnixMs))
            .ToHashSet();

        var aGuardar = novas.Where(l => !existentes.Contains((l.SensorId, l.DataHoraUnixMs))).ToList();
        db.Leituras.AddRange(aGuardar);
        await db.SaveChangesAsync(ct);
        return aGuardar.Count;
    }

    public async Task<int> ContarAsync(CancellationToken ct = default)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        return await db.Leituras.CountAsync(ct);
    }

    /// <summary>As leituras mais antigas primeiro: o servidor recebe-as pela ordem em que aconteceram.</summary>
    public async Task<IReadOnlyList<(long Id, LeituraEnvio Leitura)>> ObterLoteAsync(int tamanho, CancellationToken ct = default)
    {
        await using var db = await fabrica.CreateDbContextAsync(ct);
        var linhas = await db.Leituras.AsNoTracking()
            .OrderBy(l => l.DataHoraUnixMs).ThenBy(l => l.Id)
            .Take(tamanho)
            .ToListAsync(ct);

        return linhas
            .Select(l => (l.Id, new LeituraEnvio(
                l.SensorId, DateTimeOffset.FromUnixTimeMilliseconds(l.DataHoraUnixMs), l.Valor, l.Qualidade)))
            .ToList();
    }

    /// <summary>Apaga as leituras que o servidor confirmou. Só depois disto deixam de existir no gateway.</summary>
    public async Task RemoverAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default)
    {
        if (ids.Count == 0)
            return;
        await using var db = await fabrica.CreateDbContextAsync(ct);
        await db.Leituras.Where(l => ids.Contains(l.Id)).ExecuteDeleteAsync(ct);
    }

    /// <summary>Descarta leituras mais antigas do que a retenção, para o disco do gateway nunca encher.</summary>
    public async Task<int> RemoverAntigasAsync(TimeSpan retencao, CancellationToken ct = default)
    {
        var limite = (relogio.GetUtcNow() - retencao).ToUnixTimeMilliseconds();
        await using var db = await fabrica.CreateDbContextAsync(ct);
        return await db.Leituras.Where(l => l.DataHoraUnixMs < limite).ExecuteDeleteAsync(ct);
    }
}
