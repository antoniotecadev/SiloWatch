using SiloWatch.Domain.Analise;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Domain.Tests;

/// <summary>RN-11 / RF-22: um Crítico não reconhecido em 2 h vai para o Gestor; em 6 h, para o Director.</summary>
public class EscalonamentoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 30, 2, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan DuasHoras = TimeSpan.FromHours(2);
    private static readonly TimeSpan SeisHoras = TimeSpan.FromHours(6);

    private static ResultadoSensor Sensor() =>
        new(Guid.NewGuid(), "S3.C2.N4", 2, 4, EstadoSensor.Critico, Agora, 30, 1.2, 1.5, 25, []);

    private static Alerta Alerta(SeveridadeAlerta severidade, RegraAnalise regra = RegraAnalise.VelocidadeSubida) =>
        Entidades.Alerta.Abrir(Guid.NewGuid(), Sensor(), new Ocorrencia(regra, severidade, "..."), Agora);

    private static NivelEscalonamento? Devido(Alerta a, double horasDepois) =>
        a.EscalonamentoDevido(Agora.AddHours(horasDepois), DuasHoras, SeisHoras);

    [Fact]
    public void Critico_nao_reconhecido_vai_ao_Gestor_as_2h_e_ao_Director_as_6h()
    {
        var alerta = Alerta(SeveridadeAlerta.Critico);

        Assert.Null(Devido(alerta, 1.9));
        Assert.Equal(NivelEscalonamento.Gestor, Devido(alerta, 2));

        alerta.Escalar(NivelEscalonamento.Gestor, Agora.AddHours(2));
        Assert.Null(Devido(alerta, 5.9));                    // não repete o Gestor
        Assert.Equal(NivelEscalonamento.Director, Devido(alerta, 6));

        alerta.Escalar(NivelEscalonamento.Director, Agora.AddHours(6));
        Assert.Null(Devido(alerta, 24));                     // depois do Director, acabou
        Assert.Equal(Agora.AddHours(6), alerta.EscaladoEm);
    }

    [Fact]
    public void Sobe_um_degrau_de_cada_vez_mesmo_que_ja_tenham_passado_6h()
    {
        var alerta = Alerta(SeveridadeAlerta.Critico);

        Assert.Equal(NivelEscalonamento.Gestor, Devido(alerta, 7));
    }

    [Fact]
    public void Reconhecer_ou_tratar_para_o_escalonamento()
    {
        var reconhecido = Alerta(SeveridadeAlerta.Critico);
        reconhecido.Reconhecer("Operador", Agora.AddHours(1));
        Assert.Null(Devido(reconhecido, 3));

        var emTratamento = Alerta(SeveridadeAlerta.Critico);
        emTratamento.IniciarTratamento("Gestor", Agora.AddHours(1));
        Assert.Null(Devido(emTratamento, 3));
    }

    [Fact]
    public void Alertas_de_atencao_e_tecnicos_nao_sao_escalados()
    {
        Assert.Null(Devido(Alerta(SeveridadeAlerta.Atencao), 10));
        Assert.Null(Devido(Alerta(SeveridadeAlerta.Critico, RegraAnalise.SensorAvariado), 10));
    }

    [Fact]
    public void O_relogio_conta_desde_que_o_alerta_passou_a_critico_e_nao_desde_que_nasceu()
    {
        var alerta = Alerta(SeveridadeAlerta.Atencao);
        alerta.Actualizar(Sensor(), new Ocorrencia(RegraAnalise.VelocidadeSubida, SeveridadeAlerta.Critico, "..."), Agora.AddHours(3));

        Assert.Equal(Agora.AddHours(3), alerta.CriticoDesde);
        Assert.Null(Devido(alerta, 4));                      // só 1 h como Crítico
        Assert.Equal(NivelEscalonamento.Gestor, Devido(alerta, 5));
    }

    [Fact]
    public void Nao_se_escala_para_tras()
    {
        var alerta = Alerta(SeveridadeAlerta.Critico);
        alerta.Escalar(NivelEscalonamento.Director, Agora);

        Assert.Throws<DomainException>(() => alerta.Escalar(NivelEscalonamento.Gestor, Agora));
    }
}
