using SiloWatch.Domain.Analise;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Decisao;
using SiloWatch.Domain.Entidades;
using SiloWatch.Domain.Parametros;

namespace SiloWatch.Domain.Tests;

/// <summary>Semana 5: lotes e stock (RF-12, RF-13, HU-07), RN-06 arejamento, RN-07 risco e RN-08 escoamento.</summary>
public class DecisaoTests
{
    // 29/11/2026 12:00 UTC = 13:00 em Luanda.
    private static readonly DateTimeOffset Agora = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    private static Silo NovoSilo(decimal capacidade = 1000) =>
        new(Guid.NewGuid(), "S3", capacidade, TipoSilo.Metalico, 18, 15, Guid.NewGuid());

    // ---------- Lotes e stock ----------

    [Fact]
    public void HU07_nao_se_regista_mais_do_que_a_capacidade_livre()
    {
        var silo = NovoSilo(1000);
        silo.RegistarEntrada(Agora.AddDays(-30), 800, 13, 1, "Huambo", 280_000, Agora);

        var erro = Assert.Throws<DomainException>(() => silo.RegistarEntrada(Agora, 250, 13, 1, null, 280_000, Agora));
        Assert.Contains("200 t livres", erro.Message);

        silo.RegistarEntrada(Agora, 200, 14, 1, null, 300_000, Agora); // cabe à justa
        Assert.Equal(1000, silo.StockToneladas);
        Assert.Equal(0, silo.CapacidadeLivreToneladas);
    }

    [Theory]
    [InlineData(0, 13, 1, 100)]
    [InlineData(10, 45, 1, 100)]
    [InlineData(10, 13, 101, 100)]
    [InlineData(10, 13, 1, -1)]
    public void Lote_com_valores_invalidos_e_recusado(decimal toneladas, double humidade, double impurezas, decimal preco)
    {
        Assert.Throws<DomainException>(() => NovoSilo().RegistarEntrada(Agora, toneladas, humidade, impurezas, null, preco, Agora));
    }

    [Fact]
    public void Entrada_com_data_no_futuro_e_recusada()
    {
        Assert.Throws<DomainException>(() => NovoSilo().RegistarEntrada(Agora.AddDays(2), 10, 13, 1, null, 1, Agora));
    }

    [Fact]
    public void RF13_saida_parcial_sai_primeiro_do_lote_mais_antigo()
    {
        var silo = NovoSilo();
        var antigo = silo.RegistarEntrada(Agora.AddDays(-60), 300, 13, 1, null, 250_000, Agora);
        var recente = silo.RegistarEntrada(Agora.AddDays(-10), 500, 15, 1, null, 300_000, Agora);

        var movimentos = silo.RegistarSaida(400, "Moagem", Agora);

        Assert.Equal(2, movimentos.Count);
        Assert.Equal(EstadoLote.Esgotado, antigo.Estado);
        Assert.Equal(0, antigo.ToneladasActuais);
        Assert.Equal(400, recente.ToneladasActuais);
        Assert.Equal(400, silo.StockToneladas);
        Assert.Equal([300m, 100m], movimentos.Select(m => m.Toneladas));
    }

    [Fact]
    public void RF13_saida_total_esgota_todos_os_lotes_e_nao_se_tira_mais_do_que_o_stock()
    {
        var silo = NovoSilo();
        silo.RegistarEntrada(Agora.AddDays(-60), 300, 13, 1, null, 250_000, Agora);
        silo.RegistarEntrada(Agora.AddDays(-10), 500, 15, 1, null, 300_000, Agora);

        Assert.Throws<DomainException>(() => silo.RegistarSaida(801, "Venda", Agora));
        silo.RegistarSaida(800, "Venda", Agora);

        Assert.Equal(0, silo.StockToneladas);
        Assert.All(silo.Lotes, l => Assert.Equal(EstadoLote.Esgotado, l.Estado));
        Assert.Null(silo.DataEntradaMaisAntiga);
    }

    [Fact]
    public void Saida_sem_destino_e_recusada()
    {
        var silo = NovoSilo();
        silo.RegistarEntrada(Agora, 100, 13, 1, null, 1, Agora);
        Assert.Throws<DomainException>(() => silo.RegistarSaida(10, " ", Agora));
    }

    [Fact]
    public void Preco_e_humidade_medios_sao_pesados_pelas_toneladas()
    {
        var silo = NovoSilo();
        silo.RegistarEntrada(Agora.AddDays(-60), 300, 12, 1, null, 200_000, Agora);
        silo.RegistarEntrada(Agora.AddDays(-10), 100, 16, 1, null, 400_000, Agora);

        Assert.Equal(250_000, silo.PrecoMedioToneladaKz);   // (300×200 000 + 100×400 000) ÷ 400
        Assert.Equal(13, silo.HumidadeEntradaMedia);        // (300×12 + 100×16) ÷ 400
        Assert.Equal(Agora.AddDays(-60), silo.DataEntradaMaisAntiga);
    }

    // ---------- RN-07 ----------

    [Fact]
    public void RN07_toneladas_e_valor_em_risco()
    {
        // 800 t, 6 sensores com problema em 48 válidos → 100 t; a 280 000 Kz/t → 28 000 000 Kz.
        var (toneladas, valor) = Risco.EmRisco(800, 48, 6, 280_000);

        Assert.Equal(100, toneladas);
        Assert.Equal(28_000_000, valor);
        Assert.Equal("28 000 000 Kz", Formato.Kwanzas(valor));
    }

    [Theory]
    [InlineData(0, 48, 6)]
    [InlineData(800, 0, 0)]
    [InlineData(800, 48, 0)]
    public void RN07_sem_stock_sem_sensores_validos_ou_sem_problema_nao_ha_risco(decimal stock, int validos, int comProblema)
    {
        Assert.Equal((0m, 0m), Risco.EmRisco(stock, validos, comProblema, 280_000));
    }

    [Fact]
    public void Problema_principal_descreve_o_pior_sensor_numa_frase()
    {
        var normal = new ResultadoSensor(Guid.NewGuid(), "S3.C1.N1", 1, 1, EstadoSensor.Normal, Agora, 24, 0.1, null, 24, []);
        var quente = new ResultadoSensor(Guid.NewGuid(), "S3.C2.N4", 2, 4, EstadoSensor.Atencao, Agora, 27, 0.8, 6, 24.5,
            [new Ocorrencia(RegraAnalise.VelocidadeSubida, SeveridadeAlerta.Atencao, "...")]);

        Assert.Equal("ponto quente no cabo 2 (S3.C2.N4) a subir 0,8 °C/dia", Risco.ProblemaPrincipal([normal, quente]));
        Assert.Null(Risco.ProblemaPrincipal([normal]));
    }

    // ---------- RN-06 ----------

    private static readonly ParametrosAnalise P = new(); // ΔT mínimo 5 °C, HR máxima 75 %

    /// <summary>48 h de previsão: ar quente (25 °C, 80 %), excepto as horas indicadas, frescas e secas (17 °C, 65 %).</summary>
    private static List<HoraPrevisao> Previsao(params int[] horasFavoraveis) =>
        Enumerable.Range(0, 48).Select(i => horasFavoraveis.Contains(i)
                ? new HoraPrevisao(Agora.AddHours(i), 17, 65, 0, 0)
                : new HoraPrevisao(Agora.AddHours(i), 25, 80, 0, 0))
            .ToList();

    [Fact]
    public void HU04_quatro_horas_favoraveis_esta_noite_dao_uma_janela_com_energia()
    {
        // Horas 13 a 16 a partir das 12:00 UTC = 01:00–05:00 UTC = 02h00–06h00 em Luanda, amanhã.
        var r = Arejamento.Calcular(24, Previsao(13, 14, 15, 16), P, potenciaKw: 15, Agora);

        var janela = Assert.Single(r.Janelas);
        Assert.Equal(r.Recomendada, janela);
        Assert.Equal(4, janela.Horas);
        Assert.Equal(60, janela.EnergiaKWh);          // 15 kW × 4 h
        Assert.Equal(7, janela.DiferencaMedia);       // 24 − 17
        Assert.Contains("amanhã das 02h00 às 06h00", r.Explicacao);
        Assert.Contains("60 kWh", r.Explicacao);
    }

    [Fact]
    public void HU04_sem_horas_favoraveis_explica_porque_ar_quente_ou_humido()
    {
        var previsao = Previsao();
        previsao[5] = previsao[5] with { Temperatura = 17, HumidadeRelativa = 90 }; // fresca mas húmida

        var r = Arejamento.Calcular(24, previsao, P, 15, Agora);

        Assert.Empty(r.Janelas);
        Assert.Null(r.Recomendada);
        Assert.Contains("Não há nenhuma hora favorável", r.Explicacao);
        Assert.Contains("47 das 48 horas o ar não está pelo menos 5,0 °C mais frio", r.Explicacao);
        Assert.Contains("a humidade passa de 75%", r.Explicacao);
    }

    [Fact]
    public void RN06_uma_hora_solta_nao_chega_para_uma_janela()
    {
        var r = Arejamento.Calcular(24, Previsao(10, 20, 21), P, 15, Agora);

        var janela = Assert.Single(r.Janelas); // a de 1 h (hora 10) não conta
        Assert.Equal(Agora.AddHours(20), janela.Inicio);
        Assert.Equal(Agora.AddHours(22), janela.Fim);
    }

    [Fact]
    public void RN06_previsao_de_chuva_corta_a_janela()
    {
        var previsao = Previsao(13, 14, 15, 16);
        previsao[15] = previsao[15] with { ProbabilidadeChuva = 70 };

        var r = Arejamento.Calcular(24, previsao, P, 15, Agora);

        Assert.Single(r.Janelas); // 13–14 fica (2 h); 16 sozinha não
        Assert.Equal(2, r.Janelas[0].Horas);
        Assert.Equal(MotivoHoraDesfavoravel.Chuva, r.Horas.Single(h => h.Hora == Agora.AddHours(15)).Motivo);
    }

    [Fact]
    public void RN06_so_olha_para_as_proximas_48_horas()
    {
        var previsao = Enumerable.Range(0, 72).Select(i => new HoraPrevisao(Agora.AddHours(i), i >= 50 ? 17 : 25, 60, 0, 0)).ToList();

        var r = Arejamento.Calcular(24, previsao, P, 15, Agora);

        Assert.Equal(48, r.Horas.Count);
        Assert.Empty(r.Janelas);
    }

    [Fact]
    public void Sem_temperatura_do_grao_nao_ha_recomendacao()
    {
        var r = Arejamento.Calcular(null, Previsao(13, 14), P, 15, Agora);

        Assert.Empty(r.Janelas);
        Assert.Contains("não tem sensores válidos", r.Explicacao);
    }

    // ---------- RN-08 ----------

    private static SiloParaEscoamento Candidato(string codigo, int risco = 0, double? dias = null, double? humidade = 13,
        int diasDesdeEntrada = 30, decimal stock = 500, decimal toneladasRisco = 0, decimal valor = 0, string? problema = null) =>
        new(Guid.NewGuid(), codigo, "Moagem de Benguela", stock, risco, dias, humidade, Agora.AddDays(-diasDesdeEntrada),
            toneladasRisco, valor, problema);

    [Fact]
    public void RN08_o_silo_com_mais_risco_sai_primeiro_com_justificacao_em_portugues()
    {
        var ordem = OrdemEscoamento.Calcular(
        [
            Candidato("S1"),
            Candidato("S3", risco: 31, dias: 4, toneladasRisco: 17, valor: 4_760_000,
                problema: "ponto quente no cabo 2 (S3.C2.N4) a subir 0,8 °C/dia"),
            Candidato("S2")
        ]);

        Assert.Equal("S3", ordem[0].Silo.Codigo);
        Assert.Equal(CriterioEscoamento.Risco, ordem[0].Criterio);
        Assert.Equal(
            "Silo S3 primeiro: ponto quente no cabo 2 (S3.C2.N4) a subir 0,8 °C/dia, crítico previsto em 4,0 dias (índice de risco 31). " +
            "Cerca de 17 t em risco (4 760 000 Kz).",
            ordem[0].Justificacao);
    }

    [Fact]
    public void RN08_com_o_mesmo_risco_desempata_pelos_dias_ate_ao_critico()
    {
        var ordem = OrdemEscoamento.Calcular([Candidato("S1", risco: 31, dias: 6), Candidato("S2", risco: 31, dias: 2)]);

        Assert.Equal(["S2", "S1"], ordem.Select(o => o.Silo.Codigo));
        Assert.Equal(CriterioEscoamento.DiasAteCritico, ordem[0].Criterio);
        Assert.Contains("chega ao crítico em 2,0 dias, antes do silo S1", ordem[0].Justificacao);
    }

    [Fact]
    public void RN08_depois_pela_humidade_a_entrada_e_por_fim_FIFO()
    {
        var ordem = OrdemEscoamento.Calcular(
        [
            Candidato("S1", humidade: 13, diasDesdeEntrada: 10),
            Candidato("S2", humidade: 15.5, diasDesdeEntrada: 5),
            Candidato("S4", humidade: 13, diasDesdeEntrada: 60)
        ]);

        Assert.Equal(["S2", "S4", "S1"], ordem.Select(o => o.Silo.Codigo));
        Assert.Contains("15,5% de humidade, mais do que os 13,0% do silo S4", ordem[0].Justificacao);
        Assert.Equal(CriterioEscoamento.DataEntrada, ordem[1].Criterio);
        Assert.Contains("primeiro a entrar, primeiro a sair", ordem[1].Justificacao);
        Assert.StartsWith("Silo S1 por fim", ordem[2].Justificacao);
    }

    [Fact]
    public void RN08_previsoes_a_mais_de_30_dias_nao_contam_e_decide_a_humidade()
    {
        // Silos saudáveis: "36 dias até ao crítico" é ruído da regressão, não uma previsão útil.
        var ordem = OrdemEscoamento.Calcular([Candidato("S1", dias: 36, humidade: 13), Candidato("S2", dias: 37, humidade: 14.8)]);

        Assert.Equal(["S2", "S1"], ordem.Select(o => o.Silo.Codigo));
        Assert.Equal(CriterioEscoamento.Humidade, ordem[0].Criterio);
        Assert.DoesNotContain("dias", ordem[0].Justificacao);
    }

    [Fact]
    public void RN08_o_ultimo_lugar_explica_que_chega_ao_critico_depois()
    {
        var ordem = OrdemEscoamento.Calcular([Candidato("S1", risco: 31, dias: 6), Candidato("S2", risco: 31, dias: 2)]);

        Assert.Equal("Silo S1 por fim: só chega ao crítico em 6,0 dias, depois do silo S2.", ordem[1].Justificacao);
    }

    [Fact]
    public void RN08_silos_vazios_ficam_de_fora()
    {
        var ordem = OrdemEscoamento.Calcular([Candidato("S1", stock: 0), Candidato("S2")]);

        Assert.Equal("S2", Assert.Single(ordem).Silo.Codigo);
    }

    // ---------- RF-25 ----------

    [Fact]
    public void RF25_decisao_aceite_pode_ser_executada_e_rejeitar_exige_motivo()
    {
        var aceite = DecisaoArejamento.Aceitar(Guid.NewGuid(), Agora, Agora.AddHours(4), 60, "Gestor", null, Agora);
        aceite.MarcarExecutada("Operador", Agora.AddHours(5));
        Assert.Equal(EstadoDecisaoArejamento.Executada, aceite.Estado);
        Assert.Throws<DomainException>(() => aceite.MarcarExecutada("Operador", Agora));

        Assert.Throws<DomainException>(() => DecisaoArejamento.Rejeitar(Guid.NewGuid(), Agora, Agora.AddHours(4), 60, "Gestor", "", Agora));
        var rejeitada = DecisaoArejamento.Rejeitar(Guid.NewGuid(), Agora, Agora.AddHours(4), 60, "Gestor", "Ventilador avariado.", Agora);
        Assert.Throws<DomainException>(() => rejeitada.MarcarExecutada("Operador", Agora));
    }
}
