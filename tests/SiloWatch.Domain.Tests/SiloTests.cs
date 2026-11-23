using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Domain.Tests;

public class SiloTests
{
    private static Silo NovoSilo(string codigo = "S1") =>
        new(Guid.NewGuid(), codigo, 1000m, TipoSilo.Metalico, alturaMetros: 18, potenciaVentiladoresKw: 15, Guid.NewGuid());

    [Fact]
    public void GerarCabosESensores_cria_a_quantidade_certa_com_enderecos_unicos()
    {
        var silo = NovoSilo();

        silo.GerarCabosESensores(numeroCabos: 6, sensoresPorCabo: 8);

        Assert.Equal(6, silo.Cabos.Count);
        Assert.Equal(48, silo.TotalSensores);
        var enderecos = silo.Cabos.SelectMany(c => c.Sensores).Select(s => s.Endereco).ToList();
        Assert.Equal(48, enderecos.Distinct().Count());
        Assert.Contains("S1.C2.N4", enderecos);
    }

    [Fact]
    public void GerarCabosESensores_distribui_os_sensores_pela_altura_do_fundo_para_o_topo()
    {
        var silo = NovoSilo();

        silo.GerarCabosESensores(1, 5);

        var alturas = silo.Cabos[0].Sensores.OrderBy(s => s.Nivel).Select(s => s.AlturaMetros).ToList();
        Assert.Equal(new double[] { 3, 6, 9, 12, 15 }, alturas);
    }

    [Theory]
    [InlineData(0, 8)]
    [InlineData(13, 8)]
    [InlineData(6, 0)]
    [InlineData(6, 16)]
    public void GerarCabosESensores_fora_dos_limites_lanca_erro(int cabos, int sensores)
    {
        var silo = NovoSilo();

        Assert.Throws<DomainException>(() => silo.GerarCabosESensores(cabos, sensores));
    }

    [Fact]
    public void GerarCabosESensores_duas_vezes_lanca_erro()
    {
        var silo = NovoSilo();
        silo.GerarCabosESensores(2, 2);

        Assert.Throws<DomainException>(() => silo.GerarCabosESensores(2, 2));
    }

    [Fact]
    public void Um_cabo_fica_no_centro_e_varios_ficam_num_anel()
    {
        Assert.Equal((0d, 0d), Silo.PosicaoCabo(1, 1));

        var (x, y) = Silo.PosicaoCabo(1, 4);
        Assert.Equal(0.6, x, precision: 3);
        Assert.Equal(0.0, y, precision: 3);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Silo 1")]
    public void Codigo_vazio_ou_com_espacos_lanca_erro(string codigo)
    {
        Assert.Throws<DomainException>(() => NovoSilo(codigo));
    }

    [Fact]
    public void Capacidade_zero_lanca_erro()
    {
        Assert.Throws<DomainException>(() =>
            new Silo(Guid.NewGuid(), "S1", 0m, TipoSilo.Metalico, 18, 15, Guid.NewGuid()));
    }
}
