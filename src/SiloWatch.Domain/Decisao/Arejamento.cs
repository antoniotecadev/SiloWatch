using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Parametros;

namespace SiloWatch.Domain.Decisao;

/// <summary>Uma hora da previsão meteorológica de uma unidade (RF-23).</summary>
public sealed record HoraPrevisao(DateTimeOffset Hora, double Temperatura, double HumidadeRelativa, double PrecipitacaoMm, int? ProbabilidadeChuva);

public enum MotivoHoraDesfavoravel { Nenhum, ArQuente, ArHumido, Chuva }

/// <summary>Como ficou cada hora: favorável ou, se não, o primeiro motivo (para o gráfico e a explicação).</summary>
public sealed record AvaliacaoHora(DateTimeOffset Hora, double Temperatura, double HumidadeRelativa, bool Chuva, bool Favoravel, MotivoHoraDesfavoravel Motivo);

/// <summary>Uma janela de arejamento: horas favoráveis seguidas, com a energia estimada (RF-24).</summary>
public sealed record JanelaArejamento(
    DateTimeOffset Inicio, DateTimeOffset Fim, int Horas, double EnergiaKWh,
    double TemperaturaExteriorMedia, double HumidadeMedia, double DiferencaMedia);

public sealed record ResultadoArejamento(
    double? TemperaturaGrao, IReadOnlyList<JanelaArejamento> Janelas, JanelaArejamento? Recomendada,
    IReadOnlyList<AvaliacaoHora> Horas, string Explicacao);

/// <summary>
/// RN-06: recomendação de arejamento. Para cada hora das próximas 48 h, a hora é favorável quando:
///   temperatura média do grão − temperatura exterior ≥ ΔT mínimo (5 °C), e
///   humidade relativa exterior ≤ HR máxima (75%), e
///   não há previsão de chuva.
/// Horas favoráveis seguidas formam uma janela; só se recomendam janelas de 2 h ou mais.
/// Energia estimada = potência dos ventiladores (kW) × horas da janela.
/// </summary>
public static class Arejamento
{
    public static readonly TimeSpan Horizonte = TimeSpan.FromHours(48);
    public const int HorasMinimasJanela = 2;
    public const double ChuvaMinimaMm = 0.1;
    public const int ProbabilidadeChuvaMinima = 50;

    public static bool HaChuva(HoraPrevisao h) =>
        h.PrecipitacaoMm >= ChuvaMinimaMm || h.ProbabilidadeChuva >= ProbabilidadeChuvaMinima;

    public static ResultadoArejamento Calcular(double? temperaturaGrao, IReadOnlyList<HoraPrevisao> previsao,
        ParametrosAnalise p, double potenciaKw, DateTimeOffset agora)
    {
        var inicio = new DateTimeOffset(agora.UtcTicks - agora.UtcTicks % TimeSpan.TicksPerHour, TimeSpan.Zero);
        var horas = previsao
            .Where(h => h.Hora >= inicio && h.Hora < inicio + Horizonte)
            .OrderBy(h => h.Hora)
            .ToList();

        if (temperaturaGrao is not { } tGrao)
            return new ResultadoArejamento(null, [], null, [],
                "Sem temperatura do grão: o silo não tem sensores válidos, por isso não é possível recomendar arejamento.");
        if (horas.Count == 0)
            return new ResultadoArejamento(tGrao, [], null, [],
                "Sem previsão meteorológica para as próximas 48 h. Tente mais tarde.");

        var avaliadas = horas.Select(h =>
        {
            var motivo = tGrao - h.Temperatura < p.DeltaTMinimoArejamento ? MotivoHoraDesfavoravel.ArQuente
                : h.HumidadeRelativa > p.HumidadeMaximaArejamento ? MotivoHoraDesfavoravel.ArHumido
                : HaChuva(h) ? MotivoHoraDesfavoravel.Chuva
                : MotivoHoraDesfavoravel.Nenhum;
            return new AvaliacaoHora(h.Hora, h.Temperatura, h.HumidadeRelativa, HaChuva(h), motivo == MotivoHoraDesfavoravel.Nenhum, motivo);
        }).ToList();

        var janelas = new List<JanelaArejamento>();
        var seguidas = new List<AvaliacaoHora>();
        void Fechar()
        {
            if (seguidas.Count >= HorasMinimasJanela)
                janelas.Add(new JanelaArejamento(
                    seguidas[0].Hora, seguidas[^1].Hora.AddHours(1), seguidas.Count,
                    Math.Round(potenciaKw * seguidas.Count, 1),
                    Math.Round(seguidas.Average(x => x.Temperatura), 1),
                    Math.Round(seguidas.Average(x => x.HumidadeRelativa), 0),
                    Math.Round(tGrao - seguidas.Average(x => x.Temperatura), 1)));
            seguidas.Clear();
        }
        foreach (var h in avaliadas)
        {
            if (h.Favoravel && (seguidas.Count == 0 || h.Hora - seguidas[^1].Hora == TimeSpan.FromHours(1)))
                seguidas.Add(h);
            else
            {
                Fechar();
                if (h.Favoravel) seguidas.Add(h);
            }
        }
        Fechar();

        // A primeira janela: agir o mais cedo possível arrefece o grão antes de o problema crescer.
        var recomendada = janelas.FirstOrDefault();
        return new ResultadoArejamento(tGrao, janelas, recomendada, avaliadas, Explicar(tGrao, avaliadas, recomendada, janelas.Count, p, agora));
    }

    private static string Explicar(double tGrao, List<AvaliacaoHora> horas, JanelaArejamento? recomendada, int totalJanelas,
        ParametrosAnalise p, DateTimeOffset agora)
    {
        if (recomendada is not null)
        {
            var outras = totalJanelas > 1 ? $" Há mais {totalJanelas - 1} janela(s) nas próximas 48 h." : string.Empty;
            return $"Arejar {Formato.DiaRelativo(recomendada.Inicio, agora)} das {Formato.HoraLuanda(recomendada.Inicio)} às " +
                   $"{Formato.HoraLuanda(recomendada.Fim)} ({recomendada.Horas} h, cerca de {Formato.Numero(recomendada.EnergiaKWh, 0)} kWh): " +
                   $"o ar estará em média {Formato.Graus(recomendada.DiferencaMedia)} mais frio do que o grão " +
                   $"({Formato.Graus(tGrao)}) e com {Formato.Numero(recomendada.HumidadeMedia, 0)}% de humidade.{outras}";
        }

        var favoraveis = horas.Count(h => h.Favoravel);
        var quentes = horas.Count(h => h.Motivo == MotivoHoraDesfavoravel.ArQuente);
        var humidas = horas.Count(h => h.Temperatura <= tGrao - p.DeltaTMinimoArejamento && h.HumidadeRelativa > p.HumidadeMaximaArejamento);
        var chuva = horas.Count(h => h.Chuva);
        var partes = new List<string>();
        if (quentes > 0)
            partes.Add($"em {quentes} das {horas.Count} horas o ar não está pelo menos {Formato.Graus(p.DeltaTMinimoArejamento)} " +
                       $"mais frio do que o grão ({Formato.Graus(tGrao)}): arejar aqueceria o grão");
        if (humidas > 0)
            partes.Add($"em {humidas} horas frescas a humidade passa de {Formato.Numero(p.HumidadeMaximaArejamento, 0)}%: o grão ganharia humidade");
        if (chuva > 0)
            partes.Add($"em {chuva} horas há previsão de chuva");

        var inicio = favoraveis > 0
            ? $"Só há horas favoráveis soltas (menos de {HorasMinimasJanela} h seguidas)"
            : "Não há nenhuma hora favorável ao arejamento nas próximas 48 h";
        return partes.Count == 0 ? inicio + "." : $"{inicio}: {string.Join("; ", partes)}. Não ligue os ventiladores.";
    }
}
