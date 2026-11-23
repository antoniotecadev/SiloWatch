using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Domain.Tests;

public class GatewayTests
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Criar_devolve_a_chave_em_claro_mas_so_guarda_o_hash()
    {
        var (gateway, chave) = Gateway.Criar(Guid.NewGuid(), "Gateway Benguela", Agora);

        Assert.StartsWith(ChaveApi.Prefixo, chave);
        Assert.True(chave.Length >= ChaveApi.ComprimentoMinimo);
        Assert.Equal(64, gateway.ChaveApiHash.Length);
        Assert.DoesNotContain(chave, gateway.ChaveApiHash);
        Assert.Equal(ChaveApi.Hash(chave), gateway.ChaveApiHash);
    }

    [Fact]
    public void Duas_chaves_geradas_sao_sempre_diferentes()
    {
        Assert.NotEqual(ChaveApi.Gerar(), ChaveApi.Gerar());
    }

    [Fact]
    public void Regenerar_a_chave_invalida_a_anterior()
    {
        var (gateway, antiga) = Gateway.Criar(Guid.NewGuid(), "G1", Agora);

        var nova = gateway.RegenerarChave();

        Assert.NotEqual(ChaveApi.Hash(antiga), gateway.ChaveApiHash);
        Assert.Equal(ChaveApi.Hash(nova), gateway.ChaveApiHash);
    }

    [Fact]
    public void Chave_de_demonstracao_curta_e_recusada()
    {
        Assert.Throws<DomainException>(() => Gateway.CriarComChave(Guid.NewGuid(), "G1", "curta", Agora));
    }

    [Fact]
    public void Estado_passa_de_nunca_ligou_a_online_e_depois_a_sem_ligacao()
    {
        var (gateway, _) = Gateway.Criar(Guid.NewGuid(), "G1", Agora);
        Assert.Equal(EstadoLigacao.NuncaLigou, gateway.EstadoEm(Agora));

        gateway.RegistarContacto(Agora, leiturasPendentes: 12);
        Assert.Equal(EstadoLigacao.Online, gateway.EstadoEm(Agora.AddMinutes(2)));
        Assert.Equal(12, gateway.LeiturasPendentes);

        Assert.Equal(EstadoLigacao.SemLigacao, gateway.EstadoEm(Agora + Gateway.LimiteSemContacto + TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void Novo_conector_comeca_inactivo_e_nome_repetido_e_recusado()
    {
        var (gateway, _) = Gateway.Criar(Guid.NewGuid(), "G1", Agora);

        var conector = gateway.AdicionarConector("Simulador", TipoConector.Simulador, null);

        Assert.False(conector.Activo);
        Assert.Equal("{}", conector.ConfiguracaoJson);
        Assert.Throws<DomainException>(() => gateway.AdicionarConector("simulador", TipoConector.OpcUa, "{}"));
    }

    [Theory]
    [InlineData("isto não é json")]
    [InlineData("[1, 2, 3]")]
    public void Configuracao_do_conector_tem_de_ser_um_objecto_json(string json)
    {
        var (gateway, _) = Gateway.Criar(Guid.NewGuid(), "G1", Agora);

        Assert.Throws<DomainException>(() => gateway.AdicionarConector("OPC", TipoConector.OpcUa, json));
    }
}

public class ConectorTests
{
    private static Conector NovoConector()
    {
        var (gateway, _) = Gateway.Criar(Guid.NewGuid(), "G1", DateTimeOffset.UtcNow);
        return gateway.AdicionarConector("OPC", TipoConector.OpcUa, """{ "url": "opc.tcp://x:4840" }""");
    }

    [Fact]
    public void Mapear_o_mesmo_sensor_duas_vezes_actualiza_o_endereco()
    {
        var conector = NovoConector();
        var sensor = Guid.NewGuid();

        conector.Mapear(sensor, "ns=3;s=A");
        conector.Mapear(sensor, "ns=3;s=B");

        var mapeamento = Assert.Single(conector.Mapeamentos);
        Assert.Equal("ns=3;s=B", mapeamento.Endereco);
    }

    [Fact]
    public void Dois_sensores_nao_podem_ter_o_mesmo_endereco()
    {
        var conector = NovoConector();
        conector.Mapear(Guid.NewGuid(), "ns=3;s=A");

        Assert.Throws<DomainException>(() => conector.Mapear(Guid.NewGuid(), "ns=3;s=A"));
    }

    [Fact]
    public void Endereco_vazio_e_recusado()
    {
        Assert.Throws<DomainException>(() => NovoConector().Mapear(Guid.NewGuid(), "  "));
    }
}

public class LeituraTests
{
    [Fact]
    public void DataHora_fica_em_utc_e_sem_fraccoes_de_segundo()
    {
        var luanda = new DateTimeOffset(2026, 11, 23, 13, 0, 5, 750, TimeSpan.FromHours(1));

        var leitura = new Leitura(Guid.NewGuid(), luanda, 24.5, QualidadeLeitura.Boa);

        Assert.Equal(new DateTimeOffset(2026, 11, 23, 12, 0, 5, TimeSpan.Zero), leitura.DataHora);
        Assert.Equal(TimeSpan.Zero, leitura.DataHora.Offset);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Valor_que_nao_e_numero_e_recusado(double valor)
    {
        Assert.Throws<DomainException>(() => new Leitura(Guid.NewGuid(), DateTimeOffset.UtcNow, valor, QualidadeLeitura.Boa));
    }

    [Fact]
    public void Valor_fora_da_faixa_fisica_e_aceite_porque_detectar_avarias_e_trabalho_do_motor()
    {
        var leitura = new Leitura(Guid.NewGuid(), DateTimeOffset.UtcNow, 127.5, QualidadeLeitura.Boa);

        Assert.Equal(127.5, leitura.Valor);
    }

    [Fact]
    public void Sensor_nao_recua_a_data_da_ultima_leitura()
    {
        var sensor = new Silo(Guid.NewGuid(), "S1", 1000m, TipoSilo.Metalico, 18, 15, Guid.NewGuid());
        sensor.GerarCabosESensores(1, 1);
        var s = sensor.Cabos[0].Sensores[0];
        var t = DateTimeOffset.UtcNow;

        s.RegistarLeitura(t);
        s.RegistarLeitura(t.AddHours(-1)); // leitura antiga reenviada pelo gateway

        Assert.Equal(t, s.UltimaLeituraEm);
    }
}

/// <summary>
/// O domínio e os conectores têm enums com os mesmos nomes, porque é pelo NOME que viajam em JSON.
/// Se alguém acrescentar um valor só de um lado, este teste falha.
/// </summary>
public class EnumsDoContratoTests
{
    [Fact]
    public void QualidadeLeitura_tem_os_mesmos_nomes_nos_dois_lados() =>
        Assert.Equal(
            Enum.GetNames<QualidadeLeitura>(),
            Enum.GetNames<Connectors.QualidadeLeitura>());

    [Fact]
    public void TipoConector_tem_os_mesmos_nomes_nos_dois_lados() =>
        Assert.Equal(
            Enum.GetNames<TipoConector>(),
            Enum.GetNames<Connectors.TipoConector>());
}
