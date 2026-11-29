using SiloWatch.Domain.Comum;

namespace SiloWatch.Domain.Decisao;

/// <summary>Um silo candidato a escoamento, com o que a RN-08 precisa.</summary>
public sealed record SiloParaEscoamento(
    Guid SiloId, string Codigo, string Unidade, decimal StockToneladas, int IndiceRisco,
    double? DiasAteCritico, double? HumidadeEntrada, DateTimeOffset? DataEntrada,
    decimal ToneladasRisco, decimal ValorRiscoKz, string? Problema);

public enum CriterioEscoamento { Risco, DiasAteCritico, Humidade, DataEntrada }

public sealed record PosicaoEscoamento(int Posicao, SiloParaEscoamento Silo, CriterioEscoamento Criterio, string Justificacao);

/// <summary>
/// RN-08: ordem de escoamento. Só silos com stock, ordenados por:
///   (1) índice de risco, do maior para o menor;
///   (2) dias previstos até ao crítico, do menor para o maior (sem previsão = no fim);
///   (3) humidade à entrada do lote, da maior para a menor;
///   (4) data de entrada, da mais antiga para a mais recente (FIFO).
/// Cada posição tem uma justificação em português simples, baseada no critério que a decidiu.
///
/// Previsões a mais de 30 dias não contam como critério: num silo saudável, uma subida mínima (ruído, ciclo
/// dia/noite) dá "36 dias até ao crítico", que não diz nada sobre o grão. Nesses casos decide a humidade.
/// </summary>
public static class OrdemEscoamento
{
    public const double HorizonteDias = 30;

    public static IReadOnlyList<PosicaoEscoamento> Calcular(IEnumerable<SiloParaEscoamento> silos)
    {
        var ordenados = silos
            .Where(s => s.StockToneladas > 0)
            .Select(s => s.DiasAteCritico > HorizonteDias ? s with { DiasAteCritico = null } : s)
            .OrderByDescending(s => s.IndiceRisco)
            .ThenBy(s => s.DiasAteCritico ?? double.MaxValue)
            .ThenByDescending(s => s.HumidadeEntrada ?? double.MinValue)
            .ThenBy(s => s.DataEntrada ?? DateTimeOffset.MaxValue)
            .ToList();

        return ordenados.Select((s, i) =>
        {
            // O critério que distingue este silo do seguinte (o último compara-se com o anterior).
            var outro = i + 1 < ordenados.Count ? ordenados[i + 1] : i > 0 ? ordenados[i - 1] : null;
            var criterio = outro is null ? (s.IndiceRisco > 0 ? CriterioEscoamento.Risco : CriterioEscoamento.DataEntrada) : Decisivo(s, outro);
            return new PosicaoEscoamento(i + 1, s, criterio, Justificar(i + 1, s, outro, criterio, ultimo: i == ordenados.Count - 1 && i > 0));
        }).ToList();
    }

    private static CriterioEscoamento Decisivo(SiloParaEscoamento a, SiloParaEscoamento b)
    {
        if (a.IndiceRisco != b.IndiceRisco) return CriterioEscoamento.Risco;
        if ((a.DiasAteCritico ?? double.MaxValue) != (b.DiasAteCritico ?? double.MaxValue)) return CriterioEscoamento.DiasAteCritico;
        if ((a.HumidadeEntrada ?? double.MinValue) != (b.HumidadeEntrada ?? double.MinValue)) return CriterioEscoamento.Humidade;
        return CriterioEscoamento.DataEntrada;
    }

    private static string Justificar(int posicao, SiloParaEscoamento s, SiloParaEscoamento? outro, CriterioEscoamento criterio, bool ultimo)
    {
        var quem = posicao == 1 ? $"Silo {s.Codigo} primeiro" : ultimo ? $"Silo {s.Codigo} por fim" : $"Silo {s.Codigo} em {posicao}.º lugar";
        var dias = s.DiasAteCritico is { } d ? $", crítico previsto em {Formato.Numero(d)} dias" : string.Empty;

        var motivo = criterio switch
        {
            CriterioEscoamento.Risco when s.Problema is not null => $"{s.Problema}{dias} (índice de risco {s.IndiceRisco})",
            CriterioEscoamento.Risco when s.IndiceRisco > 0 => $"índice de risco {s.IndiceRisco}{dias}",
            CriterioEscoamento.Risco => "grão sem sinais de aquecimento",
            CriterioEscoamento.DiasAteCritico when ultimo => s.DiasAteCritico is { } dd
                ? $"só chega ao crítico em {Formato.Numero(dd)} dias, depois do silo {outro!.Codigo}"
                : $"sem previsão de chegar ao crítico nos próximos {Formato.Numero(HorizonteDias, 0)} dias",
            CriterioEscoamento.DiasAteCritico => s.DiasAteCritico is { } dd
                ? $"chega ao crítico em {Formato.Numero(dd)} dias, antes do silo {outro!.Codigo}"
                : $"sem previsão de chegar ao crítico nos próximos {Formato.Numero(HorizonteDias, 0)} dias",
            CriterioEscoamento.Humidade => (s.HumidadeEntrada, outro?.HumidadeEntrada) switch
            {
                ({ } h, { } ho) when h > ho =>
                    $"o grão entrou com {Formato.Numero(h)}% de humidade, mais do que os {Formato.Numero(ho)}% do silo {outro!.Codigo}: grão mais húmido conserva-se pior",
                ({ } h, { } ho) =>
                    $"o grão entrou com {Formato.Numero(h)}% de humidade, menos do que os {Formato.Numero(ho)}% do silo {outro!.Codigo}",
                ({ } h, _) => $"o grão entrou com {Formato.Numero(h)}% de humidade",
                _ => "sem dados de humidade à entrada"
            },
            _ => s.DataEntrada is { } e
                ? $"o lote mais antigo entrou a {Formato.DataLuanda(e)} (primeiro a entrar, primeiro a sair)"
                : "sem data de entrada registada"
        };

        var risco = s.ToneladasRisco > 0
            ? $" Cerca de {Formato.Numero((double)s.ToneladasRisco, 0)} t em risco ({Formato.Kwanzas(s.ValorRiscoKz)})."
            : string.Empty;
        return $"{quem}: {motivo}.{risco}";
    }
}
