using System.Globalization;
using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SiloWatch.Application.Relatorios;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Infrastructure.Relatorios;

/// <summary>
/// Desenha o relatório semanal (RF-32) em PDF com a QuestPDF. A biblioteca traz a fonte Lato embutida e as
/// bibliotecas nativas para Windows, Linux e macOS, por isso o PDF sai igual em qualquer servidor.
/// Licença Community (gratuita para empresas com receita anual abaixo de 1 milhão de dólares; ver ADR 0013).
/// </summary>
internal sealed class RelatorioPdf : IGeradorRelatorioPdf
{
    private const string Escuro = "#1f2937";
    private const string Cinza = "#6b7280";
    private const string Linha = "#e5e7eb";
    private const string Verde = "#2e9e5b";
    private const string Ambar = "#d99a00";
    private const string Vermelho = "#d64545";

    static RelatorioPdf() => QuestPDF.Settings.License = LicenseType.Community;

    public byte[] Gerar(RelatorioSemanal r) =>
        Document.Create(documento => documento.Page(pagina =>
        {
            pagina.Size(PageSizes.A4);
            pagina.Margin(1.6f, Unit.Centimetre);
            pagina.DefaultTextStyle(t => t.FontSize(9).FontColor(Escuro).FontFamily(Fonts.Lato));

            pagina.Header().Element(c => Cabecalho(c, r));
            pagina.Content().PaddingVertical(10).Column(col =>
            {
                col.Spacing(14);
                col.Item().Element(c => Resumo(c, r));
                col.Item().Element(c => Temperatura(c, r));
                col.Item().Element(c => Alertas(c, r));
                col.Item().Element(c => Accoes(c, r));
                col.Item().Element(c => Arejamento(c, r));
                col.Item().Element(c => Stock(c, r));
                if (r.SensoresAvariados.Count > 0)
                    col.Item().Element(c => Avariados(c, r));
                col.Item().PaddingTop(6).Text(
                    "Os limites e preços são ilustrativos e o valor em risco é uma estimativa (assume que cada sensor representa uma " +
                    "fatia igual do grão). O SiloWatch só lê dados e nunca comanda equipamentos; a decisão é sempre do operador.")
                    .FontSize(7.5f).FontColor(Cinza);
            });
            pagina.Footer().Row(linha =>
            {
                linha.RelativeItem().Text($"Gerado em {Formato.DataHoraLuanda(r.GeradoEm)} (hora de Luanda) por {r.GeradoPor}").FontSize(7.5f).FontColor(Cinza);
                linha.ConstantItem(80).AlignRight().Text(t =>
                {
                    t.DefaultTextStyle(x => x.FontSize(7.5f).FontColor(Cinza));
                    t.Span("Página ");
                    t.CurrentPageNumber();
                    t.Span(" de ");
                    t.TotalPages();
                });
            });
        })).GeneratePdf();

    // ---------- Secções ----------

    private static void Cabecalho(IContainer c, RelatorioSemanal r) => c.Column(col =>
    {
        col.Item().Row(linha =>
        {
            linha.RelativeItem().Column(esq =>
            {
                esq.Item().Text("SiloWatch · Relatório semanal").FontSize(9).FontColor(Cinza);
                esq.Item().Text($"Silo {r.Silo}").FontSize(18).Bold();
                esq.Item().Text($"{r.Unidade} · {r.Cliente} · {r.TipoGrao}").FontColor(Cinza);
            });
            linha.ConstantItem(180).AlignRight().AlignBottom().Column(dir =>
            {
                dir.Item().AlignRight().Text("Período").FontSize(8).FontColor(Cinza);
                dir.Item().AlignRight().Text($"{Formato.DataHoraLuanda(r.Desde)} a {Formato.DataHoraLuanda(r.Ate)}").SemiBold();
            });
        });
        col.Item().PaddingTop(6).LineHorizontal(1).LineColor(Linha);
    });

    private static void Resumo(IContainer c, RelatorioSemanal r)
    {
        var (texto, cor) = Estado(r.Resumo.Estado);
        c.Border(1).BorderColor(cor).Background(Colors.White).Padding(10).Column(col =>
        {
            col.Spacing(6);
            col.Item().Row(linha =>
            {
                linha.RelativeItem().Element(x => Indicador(x, "Estado no fim do período", texto, cor));
                linha.RelativeItem().Element(x => Indicador(x, "Índice de risco", $"{r.Resumo.IndiceRisco} / 100", Escuro));
                linha.RelativeItem().Element(x => Indicador(x, "Crítico previsto em",
                    r.Resumo.DiasAteCritico is { } d && d <= 30 ? $"{Formato.Numero(d)} dias" : "sem previsão", Escuro));
                linha.RelativeItem().Element(x => Indicador(x, "Em risco (estimativa)",
                    r.Resumo.ValorRiscoKz > 0 ? Formato.Kwanzas(r.Resumo.ValorRiscoKz) : "nada", r.Resumo.ValorRiscoKz > 0 ? Vermelho : Escuro));
            });
            col.Item().Text(r.Resumo.Frase).LineHeight(1.3f);
            col.Item().Text($"Alertas no período: {r.Resumo.Alertas} ({r.Resumo.AlertasCriticos} críticos, {r.Resumo.AlertasResolvidos} resolvidos, " +
                            $"{r.Resumo.AlertasEscalados} escalados). Temperatura média do grão: {(r.Resumo.TemperaturaMedia is { } m ? Formato.Graus(m) : "sem dados")}.")
                .FontSize(8).FontColor(Cinza);
        });
    }

    private static void Indicador(IContainer c, string titulo, string valor, string cor) => c.Column(col =>
    {
        col.Item().Text(titulo).FontSize(7.5f).FontColor(Cinza);
        col.Item().Text(valor).FontSize(12).Bold().FontColor(cor);
    });

    private static void Temperatura(IContainer c, RelatorioSemanal r) => c.Column(col =>
    {
        col.Item().Element(x => Titulo(x, "Temperatura do grão"));
        if (r.Temperaturas.Count < 2)
        {
            col.Item().Text("Sem leituras suficientes no período.").FontColor(Cinza);
            return;
        }
        col.Item().Height(170).Svg(Grafico(r)).FitArea();
        col.Item().PaddingTop(2).Text(
                $"Linha escura: média do silo, hora a hora. Linha vermelha: o sensor mais quente em cada hora. " +
                $"Tracejado: limite de atenção ({Formato.Graus(r.Limites.TemperaturaAtencao)}) e crítico ({Formato.Graus(r.Limites.TemperaturaCritica)}).")
            .FontSize(7.5f).FontColor(Cinza);

        if (r.SensoresMaisQuentes.Count > 0)
            col.Item().PaddingTop(6).Element(x => Tabela(x, ["Sensores mais quentes", "Máxima", "Velocidade actual", "Estado actual"], [3, 1.4f, 1.6f, 1.4f],
                r.SensoresMaisQuentes.Select(s => new[]
                {
                    s.Endereco, Formato.Graus(s.Maxima),
                    s.VelocidadeGrausDia is { } v ? $"{Formato.Numero(v, 2)} °C/dia" : "—", NomeEstadoSensor(s.Estado)
                })));
    });

    private static void Alertas(IContainer c, RelatorioSemanal r) => c.Column(col =>
    {
        col.Item().Element(x => Titulo(x, "Alertas"));
        if (r.Alertas.Count == 0)
        {
            col.Item().Text("Nenhum alerta no período.").FontColor(Cinza);
            return;
        }
        col.Item().Element(x => Tabela(x, ["Detectado", "Sensor", "Problema", "Severidade", "Reconhecido", "Resolução"], [1.4f, 1.1f, 1.8f, 1.1f, 1.8f, 3],
            r.Alertas.Select(a => new[]
            {
                Formato.DataHoraLuanda(a.CriadoEm), a.Sensor, a.Problema,
                a.Categoria == CategoriaAlerta.Tecnico ? "Técnico" : a.Severidade == SeveridadeAlerta.Critico ? "Crítico" : "Atenção",
                a.ReconhecidoPor is null ? (a.Estado == EstadoAlerta.Resolvido ? "—" : "por reconhecer") : $"{a.ReconhecidoPor}, {Formato.DataHoraLuanda(a.ReconhecidoEm!.Value)}",
                (a.Resolucao ?? NomeEstadoAlerta(a.Estado)) + (a.Escalonamento != NivelEscalonamento.Nenhum ? $" · escalado ao {a.Escalonamento}" : "")
            })));
    });

    private static void Accoes(IContainer c, RelatorioSemanal r) => c.Column(col =>
    {
        col.Item().Element(x => Titulo(x, "Acções registadas"));
        if (r.Accoes.Count == 0)
        {
            col.Item().Text("Nenhuma acção registada no período.").FontColor(Cinza);
            return;
        }
        col.Item().Element(x => Tabela(x, ["Quando", "Acção", "Detalhe", "Quem"], [1.4f, 1.5f, 4.5f, 1.6f],
            r.Accoes.Select(a => new[] { Formato.DataHoraLuanda(a.DataHora), a.Tipo, a.Descricao, a.Quem })));
    });

    private static void Arejamento(IContainer c, RelatorioSemanal r) => c.Column(col =>
    {
        var a = r.Arejamento;
        col.Item().Element(x => Titulo(x, "Arejamento"));
        col.Item().Text($"Recomendações aceites: {a.Aceites} · executadas: {a.Executadas} ({Formato.Numero(a.HorasExecutadas)} h, " +
                        $"{Formato.Numero(a.EnergiaExecutadaKWh, 0)} kWh) · rejeitadas: {a.Rejeitadas}.");
        if (a.ProximaJanela is not null)
            col.Item().PaddingTop(3).Text(t =>
            {
                t.Span("Agora: ").SemiBold();
                t.Span(a.ProximaJanela);
                if (a.Fonte is not null) t.Span($" (meteorologia: {a.Fonte})").FontColor(Cinza);
            });
    });

    private static void Stock(IContainer c, RelatorioSemanal r) => c.Column(col =>
    {
        var s = r.Stock;
        col.Item().Element(x => Titulo(x, "Stock e risco"));
        col.Item().Row(linha =>
        {
            linha.RelativeItem().Element(x => Indicador(x, "Stock no início", Toneladas(s.Inicial), Escuro));
            linha.RelativeItem().Element(x => Indicador(x, "Entradas", $"+ {Toneladas(s.Entradas)}", Escuro));
            linha.RelativeItem().Element(x => Indicador(x, "Saídas", $"- {Toneladas(s.Saidas)}", Escuro));
            linha.RelativeItem().Element(x => Indicador(x, "Stock no fim", $"{Toneladas(s.Final)} de {Toneladas(s.CapacidadeToneladas)}", Escuro));
        });
        col.Item().PaddingTop(4).Text($"Preço médio do grão em stock: {Formato.Kwanzas(s.PrecoMedioKz)}/t. " +
                                      $"Em risco no fim do período: {Toneladas(r.Resumo.ToneladasRisco)} ({Formato.Kwanzas(r.Resumo.ValorRiscoKz)}).");
        if (s.Movimentos.Count > 0)
            col.Item().PaddingTop(6).Element(x => Tabela(x, ["Quando", "Movimento", "Toneladas", "Detalhe"], [1.4f, 1, 1, 4.5f],
                s.Movimentos.Select(m => new[] { Formato.DataHoraLuanda(m.DataHora), m.Tipo, Toneladas(m.Toneladas), m.Detalhe })));
        if (s.PosicaoEscoamento is { } p)
            col.Item().PaddingTop(4).Text(t =>
            {
                t.Span($"Ordem de escoamento: {p}.º de {s.SilosNaOrdem}. ").SemiBold();
                t.Span(s.JustificacaoEscoamento ?? "");
            });
    });

    private static void Avariados(IContainer c, RelatorioSemanal r) => c.Column(col =>
    {
        col.Item().Element(x => Titulo(x, "Sensores avariados"));
        col.Item().Element(x => Tabela(x, ["Sensor", "Desde", "Motivo", "Situação"], [1.1f, 1.4f, 5, 1.2f],
            r.SensoresAvariados.Select(s => new[] { s.Sensor, Formato.DataHoraLuanda(s.Desde), s.Motivo, s.Resolvido ? "resolvido" : "por resolver" })));
    });

    // ---------- Peças comuns ----------

    private static void Titulo(IContainer c, string texto) =>
        c.PaddingBottom(4).BorderBottom(1).BorderColor(Linha).Text(texto).FontSize(11).Bold();

    private static void Tabela(IContainer c, string[] cabecalhos, float[] larguras, IEnumerable<string[]> linhas) =>
        c.Table(t =>
        {
            t.ColumnsDefinition(colunas =>
            {
                foreach (var l in larguras) colunas.RelativeColumn(l);
            });
            t.Header(h =>
            {
                foreach (var titulo in cabecalhos)
                    h.Cell().Background("#f3f4f6").Padding(3).Text(titulo).FontSize(7.5f).SemiBold();
            });
            foreach (var linha in linhas)
                foreach (var celula in linha)
                    t.Cell().BorderBottom(0.5f).BorderColor(Linha).Padding(3).Text(celula).FontSize(8);
        });

    /// <summary>Gráfico da temperatura em SVG: média e máxima do silo, hora a hora, e as linhas dos limites.</summary>
    private static string Grafico(RelatorioSemanal r)
    {
        const double largura = 520, altura = 170, esq = 34, dir = 8, topo = 8, baixo = 22;
        var pontos = r.Temperaturas;
        var minimo = Math.Floor(Math.Min(pontos.Min(p => p.Media), r.Limites.TemperaturaAtencao - 6));
        var maximo = Math.Ceiling(Math.Max(pontos.Max(p => p.Maxima), r.Limites.TemperaturaCritica + 1));
        var t0 = r.Desde.ToUnixTimeSeconds();
        var t1 = Math.Max(r.Ate.ToUnixTimeSeconds(), t0 + 1);

        double X(DateTimeOffset t) => esq + (largura - esq - dir) * (t.ToUnixTimeSeconds() - t0) / (double)(t1 - t0);
        double Y(double v) => topo + (altura - topo - baixo) * (maximo - v) / (maximo - minimo);
        static string N(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);

        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {N(largura)} {N(altura)}\">");

        // Grelha e escala de temperatura.
        var passo = maximo - minimo > 12 ? 4 : 2;
        for (var v = minimo; v <= maximo; v += passo)
        {
            svg.Append($"<line x1=\"{N(esq)}\" y1=\"{N(Y(v))}\" x2=\"{N(largura - dir)}\" y2=\"{N(Y(v))}\" stroke=\"{Linha}\" stroke-width=\"0.6\"/>");
            svg.Append($"<text x=\"{N(esq - 4)}\" y=\"{N(Y(v) + 3)}\" font-size=\"8\" text-anchor=\"end\" fill=\"{Cinza}\" font-family=\"Lato\">{N(v)}°</text>");
        }

        // Um rótulo por dia (meia-noite em Luanda).
        var dia = r.Desde.ToOffset(Formato.FusoLuanda).Date.AddDays(1);
        for (; new DateTimeOffset(dia, Formato.FusoLuanda) <= r.Ate; dia = dia.AddDays(1))
        {
            var x = X(new DateTimeOffset(dia, Formato.FusoLuanda));
            svg.Append($"<line x1=\"{N(x)}\" y1=\"{N(topo)}\" x2=\"{N(x)}\" y2=\"{N(altura - baixo)}\" stroke=\"{Linha}\" stroke-width=\"0.6\"/>");
            svg.Append($"<text x=\"{N(x)}\" y=\"{N(altura - 8)}\" font-size=\"8\" text-anchor=\"middle\" fill=\"{Cinza}\" font-family=\"Lato\">{dia.ToString("dd'/'MM", CultureInfo.InvariantCulture)}</text>");
        }

        // Limites.
        svg.Append($"<line x1=\"{N(esq)}\" y1=\"{N(Y(r.Limites.TemperaturaAtencao))}\" x2=\"{N(largura - dir)}\" y2=\"{N(Y(r.Limites.TemperaturaAtencao))}\" stroke=\"{Ambar}\" stroke-width=\"1\" stroke-dasharray=\"5,4\"/>");
        svg.Append($"<line x1=\"{N(esq)}\" y1=\"{N(Y(r.Limites.TemperaturaCritica))}\" x2=\"{N(largura - dir)}\" y2=\"{N(Y(r.Limites.TemperaturaCritica))}\" stroke=\"{Vermelho}\" stroke-width=\"1\" stroke-dasharray=\"5,4\"/>");

        // Séries (uma polyline por troço contínuo: um buraco de mais de 2 h não é ligado).
        void Serie(Func<PontoTemperaturaSilo, double> valor, string cor, double espessura)
        {
            var troco = new List<string>();
            DateTimeOffset? anterior = null;
            void Fechar()
            {
                if (troco.Count > 1)
                    svg.Append($"<polyline fill=\"none\" stroke=\"{cor}\" stroke-width=\"{N(espessura)}\" points=\"{string.Join(' ', troco)}\"/>");
                troco.Clear();
            }
            foreach (var p in pontos)
            {
                if (anterior is { } a && p.Hora - a > TimeSpan.FromHours(2)) Fechar();
                troco.Add($"{N(X(p.Hora))},{N(Y(valor(p)))}");
                anterior = p.Hora;
            }
            Fechar();
        }
        Serie(p => p.Maxima, Vermelho, 1);
        Serie(p => p.Media, Escuro, 1.6);

        svg.Append("</svg>");
        return svg.ToString();
    }

    private static (string Texto, string Cor) Estado(EstadoSilo estado) => estado switch
    {
        EstadoSilo.Normal => ("Normal", Verde),
        EstadoSilo.Atencao => ("Atenção", Ambar),
        EstadoSilo.Critico => ("Crítico", Vermelho),
        _ => ("Sem dados", Cinza)
    };

    private static string NomeEstadoSensor(EstadoSensor e) => e switch
    {
        EstadoSensor.Normal => "Normal",
        EstadoSensor.Atencao => "Atenção",
        EstadoSensor.Critico => "Crítico",
        EstadoSensor.Avariado => "Avariado",
        _ => "Sem dados"
    };

    private static string NomeEstadoAlerta(EstadoAlerta e) => e switch
    {
        EstadoAlerta.Novo => "por tratar",
        EstadoAlerta.Reconhecido => "reconhecido, por resolver",
        EstadoAlerta.EmTratamento => "em tratamento",
        _ => "resolvido"
    };

    private static string Toneladas(decimal t) =>
        $"{Math.Round(t, 0).ToString("#,0", CultureInfo.InvariantCulture).Replace(',', ' ')} t";
}
