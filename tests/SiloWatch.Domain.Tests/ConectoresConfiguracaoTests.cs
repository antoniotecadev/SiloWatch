using System.Text.Json;
using SiloWatch.Connectors.OpcUa;
using SiloWatch.Connectors.Simulador;

namespace SiloWatch.Domain.Tests;

public class ConectoresConfiguracaoTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);

    private static JsonElement Json(string texto) => JsonDocument.Parse(texto).RootElement;

    [Fact]
    public void Simulador_le_semente_e_cenarios_do_json()
    {
        var json = Json("""
            {
              "semente": 7,
              "cenarios": [
                { "tipo": "PontoQuente", "endereco": "S3.C2.N4", "inicio": "2026-11-01T00:00:00Z", "velocidadeGrausDia": 1.2 },
                { "tipo": "SensorAvariado", "endereco": "S1.C1.N1", "inicio": "2026-11-01T00:00:00Z", "avaria": "ValorParado" },
                { "tipo": "MigracaoHumidade", "inicio": "2026-11-01T00:00:00Z", "silo": "S2" }
              ]
            }
            """);

        var config = ConfiguracaoSimuladorJson.Ler(json, []);

        Assert.Equal(7, config.Semente);
        Assert.Equal(24.0, config.TemperaturaBase); // valor por omissão
        Assert.Equal(new CenarioPontoQuente("S3.C2.N4", Inicio, 1.2), config.Cenarios[0]);
        Assert.Equal(new CenarioSensorAvariado("S1.C1.N1", Inicio, TipoAvaria.ValorParado), config.Cenarios[1]);
        Assert.Equal(new CenarioMigracaoHumidade(Inicio, 0.2, "S2"), config.Cenarios[2]);
    }

    [Fact]
    public void Simulador_com_cenario_desconhecido_da_erro_claro()
    {
        var json = Json("""{ "cenarios": [ { "tipo": "Terramoto", "inicio": "2026-11-01T00:00:00Z" } ] }""");

        var erro = Assert.Throws<FormatException>(() => ConfiguracaoSimuladorJson.Ler(json, []));
        Assert.Contains("Terramoto", erro.Message);
    }

    [Fact]
    public void Sensores_de_silos_diferentes_nunca_sao_vizinhos()
    {
        // Dois silos com a mesma geometria: S1.C1.N2 e S2.C1.N2 têm o mesmo cabo e nível.
        var sensores = new List<SensorSimulado>();
        foreach (var silo in new[] { "S1", "S2" })
            for (var cabo = 1; cabo <= 3; cabo++)
                for (var nivel = 1; nivel <= 3; nivel++)
                    sensores.Add(new SensorSimulado($"{silo}.C{cabo}.N{nivel}", cabo, nivel, silo));

        var simulador = new SimuladorConector(new ConfiguracaoSimulador
        {
            Sensores = sensores,
            Cenarios = [new CenarioPontoQuente("S1.C1.N1", Inicio, 1.0)]
        }, new RelogioFixo(Inicio));

        double Subida(string e) => simulador.LerEm(e, Inicio.AddDays(2))!.Valor - simulador.LerEm(e, Inicio)!.Valor;

        Assert.InRange(Subida("S1.C1.N2"), 1.0 - 0.35, 1.0 + 0.35); // vizinho no mesmo silo
        Assert.InRange(Subida("S2.C1.N2"), -0.35, 0.35);            // mesmo cabo/nível, outro silo
        Assert.InRange(Subida("S2.C1.N1"), -0.35, 0.35);
    }

    [Fact]
    public void OpcUa_le_url_e_opcoes()
    {
        var opcoes = OpcoesOpcUa.Ler(Json("""{ "url": "opc.tcp://plc:4840", "usarSeguranca": true }"""), "pki");

        Assert.Equal("opc.tcp://plc:4840", opcoes.Url);
        Assert.True(opcoes.UsarSeguranca);
        Assert.False(opcoes.AceitarCertificadosNaoConfiaveis);
        Assert.Equal("pki", opcoes.PastaCertificados);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "url": "http://plc:4840" }""")]
    public void OpcUa_sem_url_valido_da_erro(string json)
    {
        Assert.Throws<FormatException>(() => OpcoesOpcUa.Ler(Json(json), "pki"));
    }
}
