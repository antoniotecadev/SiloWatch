using SiloWatch.Connectors.Simulador;

namespace SiloWatch.Domain.Tests;

public class SimuladorTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Silo de teste com 4 cabos e 6 níveis.</summary>
    private static List<SensorSimulado> Sensores() =>
        (from cabo in Enumerable.Range(1, 4)
         from nivel in Enumerable.Range(1, 6)
         select new SensorSimulado($"S1.C{cabo}.N{nivel}", cabo, nivel)).ToList();

    private static SimuladorConector Criar(params Cenario[] cenarios) =>
        new(new ConfiguracaoSimulador { Sensores = Sensores(), Cenarios = cenarios }, new RelogioFixo(Inicio));

    [Fact]
    public void Silo_saudavel_fica_perto_da_temperatura_base()
    {
        var simulador = Criar();

        var serie = simulador.GerarSerie("S1.C1.N6", Inicio, Inicio.AddHours(72), TimeSpan.FromMinutes(10));

        Assert.Equal(433, serie.Count);
        Assert.All(serie, l => Assert.InRange(l.Valor, 24 - 1.7, 24 + 1.7));
    }

    [Fact]
    public void Fundo_do_silo_varia_menos_do_que_o_topo()
    {
        var simulador = Criar();
        double Amplitude(string endereco)
        {
            var serie = simulador.GerarSerie(endereco, Inicio, Inicio.AddHours(24), TimeSpan.FromMinutes(10));
            return serie.Max(l => l.Valor) - serie.Min(l => l.Valor);
        }

        Assert.True(Amplitude("S1.C1.N1") < Amplitude("S1.C1.N6"));
    }

    [Fact]
    public void Ponto_quente_sobe_ao_ritmo_definido_e_os_vizinhos_a_metade()
    {
        var simulador = Criar(new CenarioPontoQuente("S1.C2.N3", Inicio, VelocidadeGrausDia: 0.8));
        var tresDiasDepois = Inicio.AddDays(3); // mesma hora do dia: o ciclo diário anula-se

        double Subida(string endereco) =>
            simulador.LerEm(endereco, tresDiasDepois)!.Valor - simulador.LerEm(endereco, Inicio)!.Valor;

        Assert.InRange(Subida("S1.C2.N3"), 2.4 - 0.35, 2.4 + 0.35);   // origem: 0,8 × 3
        Assert.InRange(Subida("S1.C2.N4"), 1.2 - 0.35, 1.2 + 0.35);   // vizinho no mesmo cabo
        Assert.InRange(Subida("S1.C3.N3"), 1.2 - 0.35, 1.2 + 0.35);   // vizinho no cabo ao lado
        Assert.InRange(Subida("S1.C4.N6"), -0.35, 0.35);             // longe: não muda
    }

    [Fact]
    public void Cabos_nas_pontas_do_anel_sao_vizinhos()
    {
        var simulador = Criar(new CenarioPontoQuente("S1.C1.N3", Inicio, 1.0));

        var subida = simulador.LerEm("S1.C4.N3", Inicio.AddDays(2))!.Valor - simulador.LerEm("S1.C4.N3", Inicio)!.Valor;

        Assert.InRange(subida, 1.0 - 0.35, 1.0 + 0.35);
    }

    [Fact]
    public void Sensor_sem_sinal_nao_devolve_leitura_depois_da_avaria()
    {
        var simulador = Criar(new CenarioSensorAvariado("S1.C1.N1", Inicio.AddHours(1), TipoAvaria.SemSinal));

        Assert.NotNull(simulador.LerEm("S1.C1.N1", Inicio));
        Assert.Null(simulador.LerEm("S1.C1.N1", Inicio.AddHours(2)));
    }

    [Fact]
    public void Sensor_parado_repete_sempre_o_mesmo_valor()
    {
        var simulador = Criar(new CenarioSensorAvariado("S1.C1.N6", Inicio, TipoAvaria.ValorParado));

        var valores = simulador.GerarSerie("S1.C1.N6", Inicio, Inicio.AddHours(48), TimeSpan.FromHours(1))
            .Select(l => l.Valor).Distinct();

        Assert.Single(valores);
    }

    [Fact]
    public void Sensor_com_valores_absurdos_sai_da_faixa_fisica()
    {
        var simulador = Criar(new CenarioSensorAvariado("S1.C1.N1", Inicio, TipoAvaria.ValoresAbsurdos));

        var serie = simulador.GerarSerie("S1.C1.N1", Inicio, Inicio.AddHours(5), TimeSpan.FromMinutes(10));

        Assert.All(serie, l => Assert.True(l.Valor is > 70 or < -10));
    }

    [Fact]
    public void Migracao_de_humidade_aquece_so_a_camada_de_topo()
    {
        var simulador = Criar(new CenarioMigracaoHumidade(Inicio, VelocidadeGrausDia: 0.5));
        double Subida(string e) => simulador.LerEm(e, Inicio.AddDays(4))!.Valor - simulador.LerEm(e, Inicio)!.Valor;

        Assert.InRange(Subida("S1.C1.N6"), 2.0 - 0.35, 2.0 + 0.35);
        Assert.InRange(Subida("S1.C1.N5"), -0.35, 0.35);
    }

    [Fact]
    public void Mesma_semente_gera_exactamente_as_mesmas_leituras()
    {
        var a = Criar().GerarSerie("S1.C2.N2", Inicio, Inicio.AddHours(6), TimeSpan.FromMinutes(10));
        var b = Criar().GerarSerie("S1.C2.N2", Inicio, Inicio.AddHours(6), TimeSpan.FromMinutes(10));

        Assert.Equal(a, b);
    }

    [Fact]
    public async Task LerAsync_usa_o_relogio_e_ignora_enderecos_desconhecidos()
    {
        var relogio = new RelogioFixo(Inicio);
        var simulador = new SimuladorConector(new ConfiguracaoSimulador { Sensores = Sensores() }, relogio);
        relogio.Avancar(TimeSpan.FromHours(5));

        var leituras = await simulador.LerAsync(["S1.C1.N1", "NAO.EXISTE"], CancellationToken.None);

        var leitura = Assert.Single(leituras);
        Assert.Equal(Inicio.AddHours(5), leitura.DataHora);
    }
}
