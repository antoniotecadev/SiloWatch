using SiloWatch.Connectors.Simulador;
using SiloWatch.Domain.Analise;
using SiloWatch.Domain.Entidades;
using SiloWatch.Domain.Parametros;

namespace SiloWatch.Domain.Tests;

/// <summary>Regras RN-01 a RN-05 (secção 5 dos requisitos).</summary>
public class MotorAnaliseTests
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly ParametrosAnalise P = new(); // 28/32 °C, 0,5/1,0 °C/dia, janela 72 h, vizinhos 4 °C

    // ---------- Ajudas ----------

    /// <summary>Série de 10 em 10 min nas últimas N horas, com valor dado por uma função das horas passadas.</summary>
    private static List<PontoSerie> Serie(double horas, Func<double, double> valor, DateTimeOffset? ate = null)
    {
        var fim = ate ?? Agora;
        var pontos = new List<PontoSerie>();
        for (var t = fim.AddHours(-horas); t <= fim; t = t.AddMinutes(10))
            pontos.Add(new PontoSerie(t, valor((t - fim.AddHours(-horas)).TotalHours)));
        return pontos;
    }

    private static List<PontoSerie> Constante(double valor, double horas = 72) => Serie(horas, _ => valor);

    /// <summary>Valor quase constante, com uma pequena oscilação (um sensor real nunca está parado).</summary>
    private static List<PontoSerie> Estavel(double valor, double horas = 72) =>
        Serie(horas, h => valor + 0.1 * Math.Sin(h));

    private static SensorParaAnalise Sensor(int cabo, int nivel, List<PontoSerie> leituras, bool jaTeveLeituras = true) =>
        new(Guid.NewGuid(), $"S1.C{cabo}.N{nivel}", cabo, nivel, leituras, jaTeveLeituras);

    /// <summary>Silo de 4 cabos × 4 níveis, todos estáveis a 24 °C, com um sensor substituído.</summary>
    private static List<SensorParaAnalise> SiloCom(int cabo, int nivel, List<PontoSerie> leiturasDoAlvo)
    {
        var sensores = new List<SensorParaAnalise>();
        for (var c = 1; c <= 4; c++)
            for (var n = 1; n <= 4; n++)
                sensores.Add(c == cabo && n == nivel ? Sensor(c, n, leiturasDoAlvo) : Sensor(c, n, Estavel(24)));
        return sensores;
    }

    private static ResultadoAnaliseSilo Analisar(List<SensorParaAnalise> sensores, ParametrosAnalise? p = null, DateTimeOffset? agora = null) =>
        MotorAnalise.AnalisarSilo(Guid.NewGuid(), "S1", p ?? P, sensores, agora ?? Agora);

    private static ResultadoSensor Alvo(ResultadoAnaliseSilo r, int cabo = 2, int nivel = 2) =>
        r.Sensores.Single(s => s.Cabo == cabo && s.Nivel == nivel);

    // ---------- Regressão ----------

    [Fact]
    public void Regressao_de_uma_recta_perfeita_da_a_inclinacao_exacta()
    {
        var serie = Serie(72, h => 24 + 0.8 * h / 24);

        Assert.Equal(0.8, Regressao.VelocidadeGrausDia(serie)!.Value, precision: 6);
    }

    [Fact]
    public void Regressao_ignora_o_ruido_e_um_pico_isolado()
    {
        // Subida de 0,6 °C/dia com ruído e uma leitura anómala de +3 °C a meio.
        var serie = Serie(72, h => 24 + 0.6 * h / 24 + (Math.Sin(h * 7) * 0.15) + (Math.Abs(h - 36) < 0.01 ? 3 : 0));

        Assert.InRange(Regressao.VelocidadeGrausDia(serie)!.Value, 0.55, 0.65);
    }

    [Fact]
    public void Regressao_precisa_de_pelo_menos_dois_instantes_diferentes()
    {
        Assert.Null(Regressao.VelocidadeGrausDia([new PontoSerie(Agora, 24)]));
        Assert.Null(Regressao.VelocidadeGrausDia([new PontoSerie(Agora, 24), new PontoSerie(Agora, 25)]));
    }

    // ---------- RN-01 ----------

    [Theory]
    [InlineData(27.9, EstadoSensor.Normal)]
    [InlineData(28.0, EstadoSensor.Atencao)]
    [InlineData(31.9, EstadoSensor.Atencao)]
    [InlineData(32.0, EstadoSensor.Critico)]
    public void RN01_limite_absoluto(double temperatura, EstadoSensor esperado)
    {
        var r = Analisar(SiloCom(2, 2, Estavel(temperatura)));

        Assert.Equal(esperado, Alvo(r).Estado);
        if (esperado != EstadoSensor.Normal)
            Assert.Contains(Alvo(r).Ocorrencias, o => o.Regra == RegraAnalise.TemperaturaAbsoluta);
    }

    // ---------- RN-02 ----------

    [Fact]
    public void RN02_HU02_sobe_0_8_por_dia_durante_72h_da_atencao_com_dias_ate_ao_critico()
    {
        // HU-02: "Dado um sensor que sobe 0,8 °C/dia durante 72 h, o sistema cria um alerta de Atenção
        // com a velocidade e os dias previstos até ao crítico." Começa a 23 °C e acaba a 25,4 °C.
        var r = Analisar(SiloCom(2, 2, Serie(72, h => 23 + 0.8 * h / 24)));
        var alvo = Alvo(r);

        Assert.Equal(EstadoSensor.Atencao, alvo.Estado);
        Assert.Equal(0.8, alvo.VelocidadeGrausDia!.Value, precision: 2);
        Assert.Equal((32 - 25.4) / 0.8, alvo.DiasAteCritico!.Value, precision: 1); // ≈ 8,3 dias
        var ocorrencia = Assert.Single(alvo.Ocorrencias);
        Assert.Equal(RegraAnalise.VelocidadeSubida, ocorrencia.Regra);
        Assert.Contains("0,80 °C/dia", ocorrencia.Explicacao);
        Assert.Contains("8,3 dias", ocorrencia.Explicacao);
    }

    [Fact]
    public void RN02_acima_da_velocidade_critica_e_critico()
    {
        var r = Analisar(SiloCom(2, 2, Serie(72, h => 22 + 1.2 * h / 24)));

        Assert.Equal(EstadoSensor.Critico, Alvo(r).Estado);
    }

    [Fact]
    public void RN02_a_menos_de_3_dias_do_critico_e_critico_mesmo_abaixo_da_velocidade_critica()
    {
        // Sobe 0,6 °C/dia (abaixo do crítico de 1,0) e acaba em 30,4 °C: chega aos 32 °C em (32 − 30,4) ÷ 0,6 = 2,7 dias.
        var r = Analisar(SiloCom(2, 2, Serie(72, h => 28.6 + 0.6 * h / 24)));
        var alvo = Alvo(r);

        Assert.Equal(EstadoSensor.Critico, alvo.Estado);
        Assert.InRange(alvo.DiasAteCritico!.Value, 2.5, 2.9);
        Assert.Contains(alvo.Ocorrencias, o => o.Regra == RegraAnalise.VelocidadeSubida && o.Severidade == SeveridadeAlerta.Critico);
    }

    [Fact]
    public void RN02_com_historico_curto_nao_calcula_velocidade()
    {
        // 12 h de dados numa janela de 72 h: o ciclo dia/noite pareceria uma subida rápida.
        var r = Analisar(SiloCom(2, 2, Serie(12, h => 24 + 2 * h / 24)));
        var alvo = Alvo(r);

        Assert.Null(alvo.VelocidadeGrausDia);
        Assert.Equal(EstadoSensor.Normal, alvo.Estado);
    }

    [Fact]
    public void Temperatura_a_descer_nao_tem_dias_ate_ao_critico()
    {
        var r = Analisar(SiloCom(2, 2, Serie(72, h => 26 - 0.5 * h / 24)));

        Assert.Null(Alvo(r).DiasAteCritico);
        Assert.Equal(EstadoSensor.Normal, Alvo(r).Estado);
    }

    // ---------- RN-03 ----------

    [Fact]
    public void RN03_muito_acima_da_media_dos_vizinhos_da_atencao()
    {
        // 27,5 °C ainda está abaixo dos 28 °C (RN-01), mas os vizinhos estão a 24 °C: 3,5 °C de diferença,
        // acima de um limite de 3 °C (sobreposto no silo; o valor por omissão é 4 °C).
        var r = Analisar(SiloCom(2, 2, Estavel(27.5)), new ParametrosAnalise { DeltaVizinhos = 3 });
        var alvo = Alvo(r);

        Assert.Equal(EstadoSensor.Atencao, alvo.Estado);
        var ocorrencia = Assert.Single(alvo.Ocorrencias);
        Assert.Equal(RegraAnalise.ComparacaoVizinhos, ocorrencia.Regra);
        Assert.Contains("4 sensores vizinhos", ocorrencia.Explicacao);
    }

    [Fact]
    public void Vizinhos_sao_o_nivel_acima_e_abaixo_e_os_cabos_ao_lado_em_anel()
    {
        Assert.Equal([(1, 1), (1, 3), (6, 2), (2, 2)], MotorAnalise.Vizinhos(1, 2, 6).ToList());
        Assert.Equal([(1, 1), (1, 3)], MotorAnalise.Vizinhos(1, 2, 1).ToList());
        Assert.Equal([(2, 1), (2, 3), (1, 2)], MotorAnalise.Vizinhos(2, 2, 2).ToList());
    }

    [Fact]
    public void Estado_final_e_o_pior_das_regras()
    {
        // 32,5 °C: RN-01 Crítico e RN-03 Atenção (8,5 °C acima dos vizinhos) → Crítico.
        var alvo = Alvo(Analisar(SiloCom(2, 2, Estavel(32.5))));

        Assert.Equal(EstadoSensor.Critico, alvo.Estado);
        Assert.Equal(2, alvo.Ocorrencias.Count);
    }

    // ---------- RN-04 ----------

    [Fact]
    public void RN04_sem_leituras_ha_mais_de_3_intervalos_e_avariado()
    {
        var parouHa40Min = Serie(72, _ => 24, ate: Agora.AddMinutes(-40));
        var r = Analisar(SiloCom(2, 2, parouHa40Min));

        Assert.Equal(EstadoSensor.Avariado, Alvo(r).Estado);
        Assert.Contains("não envia leituras", Alvo(r).Ocorrencias.Single().Explicacao);
        Assert.Equal(CategoriaAlerta.Tecnico, Alvo(r).Ocorrencias.Single().Categoria);
    }

    [Fact]
    public void RN04_valor_fora_da_faixa_fisica_e_avariado()
    {
        var serie = Estavel(24);
        serie[^1] = serie[^1] with { Valor = 127.5 };

        Assert.Equal(EstadoSensor.Avariado, Alvo(Analisar(SiloCom(2, 2, serie))).Estado);
    }

    [Fact]
    public void RN04_salto_impossivel_entre_leituras_seguidas_e_avariado()
    {
        var serie = Estavel(24);
        serie[^1] = serie[^1] with { Valor = 33 }; // +9 °C em 10 minutos

        var alvo = Alvo(Analisar(SiloCom(2, 2, serie)));
        Assert.Equal(EstadoSensor.Avariado, alvo.Estado);
        Assert.Contains("Salto impossível", alvo.Ocorrencias.Single().Explicacao);
    }

    [Fact]
    public void RN04_valor_parado_48h_e_avariado()
    {
        var alvo = Alvo(Analisar(SiloCom(2, 2, Constante(24.3))));

        Assert.Equal(EstadoSensor.Avariado, alvo.Estado);
        Assert.Contains("parado", alvo.Ocorrencias.Single().Explicacao);
    }

    [Fact]
    public void RN04_parado_ha_menos_de_48h_ainda_nao_e_avariado()
    {
        var alvo = Alvo(Analisar(SiloCom(2, 2, Constante(24.3, horas: 30))));

        Assert.NotEqual(EstadoSensor.Avariado, alvo.Estado);
    }

    [Fact]
    public void Sensor_que_nunca_teve_leituras_fica_sem_dados_e_nao_avariado()
    {
        var sensores = SiloCom(2, 2, []);
        sensores[5] = sensores[5] with { JaTeveLeituras = false }; // (2,2) é o 6.º da lista

        var alvo = Alvo(Analisar(sensores));
        Assert.Equal(EstadoSensor.SemDados, alvo.Estado);
        Assert.Empty(alvo.Ocorrencias);
    }

    [Fact]
    public void RF17_sensor_avariado_nao_entra_na_media_dos_vizinhos_nem_no_indice()
    {
        // O (2,2) dá valores absurdos; o (2,3), por cima dele, está a 27,5 °C.
        var absurdo = Estavel(24);
        absurdo[^1] = absurdo[^1] with { Valor = -45 };
        var sensores = SiloCom(2, 2, absurdo);
        sensores[6] = sensores[6] with { Leituras = Estavel(27.5) }; // (2,3)

        var r = Analisar(sensores);

        Assert.Equal(15, r.SensoresValidos);
        Assert.Equal(1, r.SensoresAvariados);
        // A média dos vizinhos do (2,3) não inclui os −45 °C do (2,2): são (2,4), (1,3) e (3,3), a 24 °C.
        Assert.Equal(24, Alvo(r, 2, 3).MediaVizinhos!.Value, precision: 1);
    }

    [Fact]
    public void Silo_inteiro_sem_dados_recentes_e_falta_de_comunicacao_e_nao_avaria_de_todos_os_sensores()
    {
        // O gateway está sem internet há 2 h: nenhum sensor tem leituras recentes.
        var sensores = new List<SensorParaAnalise>();
        for (var c = 1; c <= 4; c++)
            for (var n = 1; n <= 4; n++)
                sensores.Add(Sensor(c, n, Serie(72, h => 24 + 0.1 * Math.Sin(h), ate: Agora.AddHours(-2))));

        var r = Analisar(sensores);

        Assert.True(r.SemComunicacao);
        Assert.Equal(0, r.SensoresAvariados);
        Assert.Equal(EstadoSilo.Normal, r.Estado);
        Assert.Equal(Agora.AddHours(-2), r.DadosAte);
    }

    // ---------- RN-05 ----------

    [Theory]
    [InlineData(new[] { EstadoSensor.Normal, EstadoSensor.Normal }, 0)]
    [InlineData(new[] { EstadoSensor.Atencao, EstadoSensor.Normal, EstadoSensor.Normal, EstadoSensor.Normal }, 40)]  // 0,6×50 + 0,4×100×1/4
    [InlineData(new[] { EstadoSensor.Critico, EstadoSensor.Normal, EstadoSensor.Normal, EstadoSensor.Normal }, 70)]  // 0,6×100 + 10
    [InlineData(new[] { EstadoSensor.Critico, EstadoSensor.Critico }, 100)]
    public void RN05_indice_de_risco(EstadoSensor[] estados, int esperado)
    {
        Assert.Equal(esperado, MotorAnalise.IndiceRisco(estados));
    }

    [Theory]
    [InlineData(0, EstadoSilo.Normal)]
    [InlineData(29, EstadoSilo.Normal)]
    [InlineData(30, EstadoSilo.Atencao)]
    [InlineData(59, EstadoSilo.Atencao)]
    [InlineData(60, EstadoSilo.Critico)]
    public void RN05_estado_do_silo(int indice, EstadoSilo esperado)
    {
        Assert.Equal(esperado, MotorAnalise.EstadoDoIndice(indice));
    }

    [Fact]
    public void Um_sensor_em_atencao_em_48_poe_o_silo_em_atencao()
    {
        // 0,6 × 50 + 0,4 × 100 × 1/48 = 30,8 → 31 → Atenção. Um só ponto quente chega para o silo mudar de cor.
        var estados = Enumerable.Repeat(EstadoSensor.Normal, 47).Append(EstadoSensor.Atencao).ToList();

        Assert.Equal(31, MotorAnalise.IndiceRisco(estados));
        Assert.Equal(EstadoSilo.Atencao, MotorAnalise.EstadoDoIndice(31));
    }

    [Fact]
    public void Silo_sem_sensores_validos_fica_sem_dados()
    {
        var sensores = Enumerable.Range(1, 4).Select(n => Sensor(1, n, [], jaTeveLeituras: false)).ToList();

        var r = Analisar(sensores);
        Assert.Equal(EstadoSilo.SemDados, r.Estado);
        Assert.Equal(0, r.IndiceRisco);
    }

    // ---------- Com o simulador verdadeiro (o mesmo que o gateway usa) ----------

    private static List<SensorSimulado> SiloSimulado() =>
        (from cabo in Enumerable.Range(1, 6)
         from nivel in Enumerable.Range(1, 8)
         select new SensorSimulado($"S3.C{cabo}.N{nivel}", cabo, nivel, "S3")).ToList();

    private static List<SensorParaAnalise> LerDoSimulador(params Cenario[] cenarios) => LerDoSimulador(Agora, cenarios);

    private static List<SensorParaAnalise> LerDoSimulador(DateTimeOffset agora, params Cenario[] cenarios)
    {
        var simulador = new SimuladorConector(
            new ConfiguracaoSimulador { Sensores = SiloSimulado(), Cenarios = cenarios }, new RelogioFixo(agora));
        return SiloSimulado().Select(s => new SensorParaAnalise(
                Guid.NewGuid(), s.Endereco, s.Cabo, s.Nivel,
                simulador.GerarSerie(s.Endereco, agora.AddHours(-72), agora, TimeSpan.FromMinutes(10))
                    .Select(l => new PontoSerie(l.DataHora, l.Valor)).ToList(),
                JaTeveLeituras: true))
            .ToList();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(11)]
    [InlineData(17)]
    public void Silo_saudavel_do_simulador_fica_todo_normal_a_qualquer_hora(int hora)
    {
        // O ciclo dia/noite do topo do silo não pode parecer um ponto quente (falso alarme).
        var agora = Agora.Date.AddHours(hora);
        var r = MotorAnalise.AnalisarSilo(Guid.NewGuid(), "S3", P, LerDoSimulador(new DateTimeOffset(agora, TimeSpan.Zero)), new DateTimeOffset(agora, TimeSpan.Zero));

        Assert.Equal(EstadoSilo.Normal, r.Estado);
        Assert.Equal(48, r.SensoresValidos);
        Assert.All(r.Sensores, s => Assert.Equal(EstadoSensor.Normal, s.Estado));
    }

    [Fact]
    public void Ponto_quente_do_simulador_e_detectado_antes_do_limite_critico()
    {
        // Ponto quente no S3.C2.N4 há 4 dias, a 0,8 °C/dia: o sensor ainda está abaixo dos 28 °C,
        // mas a velocidade já denuncia o problema. É o passo 4 do guião da demonstração.
        var r = MotorAnalise.AnalisarSilo(Guid.NewGuid(), "S3", P,
            LerDoSimulador(new CenarioPontoQuente("S3.C2.N4", Agora.AddDays(-4), 0.8)), Agora);
        var alvo = r.Sensores.Single(s => s.Endereco == "S3.C2.N4");

        Assert.Equal(EstadoSensor.Atencao, alvo.Estado);
        Assert.True(alvo.Temperatura < P.TemperaturaAtencao);
        Assert.InRange(alvo.VelocidadeGrausDia!.Value, 0.7, 0.9);
        Assert.InRange(alvo.DiasAteCritico!.Value, 5, 7);
        Assert.Equal(EstadoSilo.Atencao, r.Estado);
        Assert.Equal(1, r.SensoresAtencao + r.SensoresCriticos);
    }

    [Fact]
    public void Ponto_quente_do_simulador_passa_a_critico_quando_o_critico_fica_a_menos_de_3_dias()
    {
        var r = MotorAnalise.AnalisarSilo(Guid.NewGuid(), "S3", P,
            LerDoSimulador(new CenarioPontoQuente("S3.C2.N4", Agora.AddDays(-7.5), 0.8)), Agora);
        var alvo = r.Sensores.Single(s => s.Endereco == "S3.C2.N4");

        Assert.Equal(EstadoSensor.Critico, alvo.Estado);
        Assert.Equal(EstadoSilo.Critico, r.Estado);
    }

    [Theory]
    [InlineData(TipoAvaria.SemSinal)]
    [InlineData(TipoAvaria.ValorParado)]
    [InlineData(TipoAvaria.ValoresAbsurdos)]
    public void Avarias_do_simulador_sao_detectadas(TipoAvaria avaria)
    {
        var r = MotorAnalise.AnalisarSilo(Guid.NewGuid(), "S3", P,
            LerDoSimulador(new CenarioSensorAvariado("S3.C1.N1", Agora.AddDays(-2.5), avaria)), Agora);

        Assert.Equal(EstadoSensor.Avariado, r.Sensores.Single(s => s.Endereco == "S3.C1.N1").Estado);
        Assert.Equal(47, r.SensoresValidos);
        Assert.Equal(EstadoSilo.Normal, r.Estado); // um sensor avariado não conta no risco
    }
}
