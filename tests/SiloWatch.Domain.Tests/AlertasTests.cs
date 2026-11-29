using SiloWatch.Domain.Analise;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Domain.Tests;

/// <summary>RF-18, RF-19, RN-09 (ciclo de vida) e RN-10 (sem repetição).</summary>
public class AlertasTests
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid SiloId = Guid.NewGuid();
    private static readonly Guid SensorId = Guid.NewGuid();

    private static Ocorrencia Velocidade(SeveridadeAlerta severidade) =>
        new(RegraAnalise.VelocidadeSubida, severidade, $"A subir ({severidade}).");

    private static ResultadoSensor Sensor(EstadoSensor estado, params Ocorrencia[] ocorrencias) =>
        new(SensorId, "S3.C2.N4", 2, 4, estado, Agora, 27, 0.8, 6, 24.5, ocorrencias);

    private static ResultadoAnaliseSilo Resultado(params ResultadoSensor[] sensores) =>
        new(SiloId, "S3", Agora, Agora, false, 31, EstadoSilo.Atencao, sensores.Length, 1, 0, 0, 0, 6, sensores);

    private static Alerta AlertaNovo() =>
        Alerta.Abrir(SiloId, Sensor(EstadoSensor.Atencao), Velocidade(SeveridadeAlerta.Atencao), Agora);

    // ---------- RN-10 ----------

    [Fact]
    public void Ocorrencia_nova_cria_um_alerta_novo_com_explicacao_e_valores()
    {
        var novos = GestorAlertas.Reconciliar(
            Resultado(Sensor(EstadoSensor.Atencao, Velocidade(SeveridadeAlerta.Atencao))), [], Agora);

        var alerta = Assert.Single(novos);
        Assert.Equal(EstadoAlerta.Novo, alerta.Estado);
        Assert.Equal(RegraAnalise.VelocidadeSubida, alerta.Regra);
        Assert.Equal(CategoriaAlerta.Operacional, alerta.Categoria);
        Assert.Equal("S3.C2.N4", alerta.Sensor);
        Assert.Equal(0.8, alerta.VelocidadeGrausDia);
        Assert.Equal(6, alerta.DiasAteCritico);
        Assert.True(alerta.PrecisaNotificacao);
    }

    [Fact]
    public void RN10_o_mesmo_sensor_e_regra_actualiza_o_alerta_aberto_em_vez_de_criar_outro()
    {
        var aberto = AlertaNovo();

        var novos = GestorAlertas.Reconciliar(
            Resultado(Sensor(EstadoSensor.Atencao, Velocidade(SeveridadeAlerta.Atencao))), [aberto], Agora.AddMinutes(10));

        Assert.Empty(novos);
        Assert.Equal(Agora.AddMinutes(10), aberto.ActualizadoEm);
    }

    [Fact]
    public void HU02_se_a_subida_continuar_o_mesmo_alerta_passa_a_critico_e_volta_a_notificar()
    {
        var aberto = AlertaNovo();
        aberto.MarcarNotificado();
        Assert.False(aberto.PrecisaNotificacao);

        GestorAlertas.Reconciliar(
            Resultado(Sensor(EstadoSensor.Critico, Velocidade(SeveridadeAlerta.Critico))), [aberto], Agora.AddHours(1));

        Assert.Equal(SeveridadeAlerta.Critico, aberto.Severidade);
        Assert.True(aberto.PrecisaNotificacao);
    }

    [Fact]
    public void A_severidade_nunca_desce_enquanto_o_alerta_esta_aberto()
    {
        var aberto = Alerta.Abrir(SiloId, Sensor(EstadoSensor.Critico), Velocidade(SeveridadeAlerta.Critico), Agora);

        GestorAlertas.Reconciliar(
            Resultado(Sensor(EstadoSensor.Atencao, Velocidade(SeveridadeAlerta.Atencao))), [aberto], Agora.AddHours(1));

        Assert.Equal(SeveridadeAlerta.Critico, aberto.Severidade);
    }

    [Fact]
    public void Regras_diferentes_no_mesmo_sensor_sao_alertas_diferentes()
    {
        var aberto = AlertaNovo();
        var absoluta = new Ocorrencia(RegraAnalise.TemperaturaAbsoluta, SeveridadeAlerta.Atencao, "Acima de 28 °C.");

        var novos = GestorAlertas.Reconciliar(
            Resultado(Sensor(EstadoSensor.Atencao, Velocidade(SeveridadeAlerta.Atencao), absoluta)), [aberto], Agora);

        Assert.Equal(RegraAnalise.TemperaturaAbsoluta, Assert.Single(novos).Regra);
    }

    [Fact]
    public void Sensor_avariado_gera_alerta_tecnico()
    {
        var avaria = new Ocorrencia(RegraAnalise.SensorAvariado, SeveridadeAlerta.Atencao, "Sem leituras.");

        var alerta = Assert.Single(GestorAlertas.Reconciliar(Resultado(Sensor(EstadoSensor.Avariado, avaria)), [], Agora));

        Assert.Equal(CategoriaAlerta.Tecnico, alerta.Categoria);
    }

    // ---------- RN-09: resolução automática ----------

    [Fact]
    public void RN09_condicao_normal_durante_24h_resolve_sozinho()
    {
        var aberto = AlertaNovo();
        var normal = Resultado(Sensor(EstadoSensor.Normal));

        GestorAlertas.Reconciliar(normal, [aberto], Agora.AddHours(1));
        GestorAlertas.Reconciliar(normal, [aberto], Agora.AddHours(24));
        Assert.True(aberto.Aberto); // só 23 h normais

        GestorAlertas.Reconciliar(normal, [aberto], Agora.AddHours(25));
        Assert.Equal(EstadoAlerta.Resolvido, aberto.Estado);
        Assert.Equal("SiloWatch (automático)", aberto.ResolvidoPor);
    }

    [Fact]
    public void RN09_se_o_problema_volta_o_relogio_das_24h_recomeca()
    {
        var aberto = AlertaNovo();

        GestorAlertas.Reconciliar(Resultado(Sensor(EstadoSensor.Normal)), [aberto], Agora.AddHours(1));
        GestorAlertas.Reconciliar(Resultado(Sensor(EstadoSensor.Atencao, Velocidade(SeveridadeAlerta.Atencao))), [aberto], Agora.AddHours(20));
        GestorAlertas.Reconciliar(Resultado(Sensor(EstadoSensor.Normal)), [aberto], Agora.AddHours(30));

        Assert.True(aberto.Aberto);
        Assert.Equal(Agora.AddHours(30), aberto.CondicaoNormalDesde);
    }

    [Fact]
    public void Sensor_que_ficou_avariado_nao_conta_tempo_normal_nos_alertas_de_temperatura()
    {
        var aberto = AlertaNovo();
        var avaria = new Ocorrencia(RegraAnalise.SensorAvariado, SeveridadeAlerta.Atencao, "Sem leituras.");

        GestorAlertas.Reconciliar(Resultado(Sensor(EstadoSensor.Avariado, avaria)), [aberto], Agora.AddHours(30));

        Assert.Null(aberto.CondicaoNormalDesde);
    }

    // ---------- RN-09 / RF-19: acções das pessoas ----------

    [Fact]
    public void Ciclo_completo_novo_reconhecido_em_tratamento_resolvido_com_quem_e_quando()
    {
        var alerta = AlertaNovo();

        alerta.Reconhecer("Operador Ana", Agora.AddMinutes(5));
        alerta.IniciarTratamento("Gestor João", Agora.AddMinutes(20));
        alerta.Resolver("Gestor João", TipoAccao.Arejamento, "Arejamento das 02h00 às 06h00.", Agora.AddHours(8));

        Assert.Equal(EstadoAlerta.Resolvido, alerta.Estado);
        Assert.Equal(("Operador Ana", Agora.AddMinutes(5)), (alerta.ReconhecidoPor, alerta.ReconhecidoEm!.Value));
        Assert.Equal(("Gestor João", Agora.AddMinutes(20)), (alerta.TratamentoPor, alerta.TratamentoEm!.Value));
        Assert.Equal(TipoAccao.Arejamento, alerta.Accao);
        Assert.False(alerta.PrecisaNotificacao);
    }

    [Fact]
    public void RN09_resolver_sem_descrever_a_accao_e_recusado()
    {
        var alerta = AlertaNovo();

        Assert.Throws<DomainException>(() => alerta.Resolver("Ana", TipoAccao.Inspeccao, "  ", Agora));
        Assert.True(alerta.Aberto);
    }

    [Fact]
    public void Nao_se_reconhece_duas_vezes_nem_se_mexe_num_alerta_resolvido()
    {
        var alerta = AlertaNovo();
        alerta.Reconhecer("Ana", Agora);

        Assert.Throws<DomainException>(() => alerta.Reconhecer("Ana", Agora));

        alerta.Resolver("Ana", TipoAccao.Inspeccao, "Sensor limpo.", Agora);
        Assert.Throws<DomainException>(() => alerta.IniciarTratamento("Ana", Agora));
        Assert.Throws<DomainException>(() => alerta.Resolver("Ana", TipoAccao.Inspeccao, "De novo.", Agora));
    }

    [Fact]
    public void Operacao_sem_utilizador_e_recusada()
    {
        Assert.Throws<DomainException>(() => AlertaNovo().Reconhecer("", Agora));
    }

    [Fact]
    public void Alerta_resolvido_nao_e_actualizado_e_o_proximo_problema_abre_um_alerta_novo()
    {
        var resolvido = AlertaNovo();
        resolvido.Resolver("Ana", TipoAccao.Arejamento, "Arejado.", Agora);

        var novos = GestorAlertas.Reconciliar(
            Resultado(Sensor(EstadoSensor.Atencao, Velocidade(SeveridadeAlerta.Atencao))), [resolvido], Agora.AddDays(2));

        Assert.Single(novos);
    }
}
