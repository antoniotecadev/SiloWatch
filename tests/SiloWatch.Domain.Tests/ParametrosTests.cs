using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;
using SiloWatch.Domain.Parametros;

namespace SiloWatch.Domain.Tests;

public class ParametrosTests
{
    private static Silo NovoSilo() =>
        new(Guid.NewGuid(), "S1", 1000m, TipoSilo.Metalico, 18, 15, Guid.NewGuid());

    [Fact]
    public void Valores_por_omissao_sao_validos()
    {
        var parametros = new ParametrosAnalise();

        parametros.Validar(); // não lança
    }

    [Fact]
    public void Sobreposicao_do_silo_muda_o_efectivo_mas_nao_o_tipo_de_grao()
    {
        var doTipoGrao = new ParametrosAnalise();
        var silo = NovoSilo();

        silo.DefinirParametro("TemperaturaCritica", 35, doTipoGrao);
        var efectivos = silo.ParametrosEfectivos(doTipoGrao);

        Assert.Equal(35, efectivos.TemperaturaCritica);
        Assert.Equal(32, doTipoGrao.TemperaturaCritica);
    }

    [Fact]
    public void Chave_aceita_maiusculas_e_minusculas_diferentes()
    {
        var silo = NovoSilo();

        silo.DefinirParametro("temperaturacritica", 34, new ParametrosAnalise());

        Assert.Equal("TemperaturaCritica", silo.Parametros.Single().Chave);
    }

    [Fact]
    public void Definir_o_mesmo_parametro_duas_vezes_actualiza_em_vez_de_duplicar()
    {
        var silo = NovoSilo();
        var doTipoGrao = new ParametrosAnalise();

        silo.DefinirParametro("TemperaturaCritica", 34, doTipoGrao);
        silo.DefinirParametro("TemperaturaCritica", 36, doTipoGrao);

        Assert.Equal(36, silo.Parametros.Single().Valor);
    }

    [Fact]
    public void Sobreposicao_que_deixa_os_parametros_invalidos_e_recusada_e_nao_fica_guardada()
    {
        var silo = NovoSilo();

        // Crítica abaixo da atenção (28 °C) não faz sentido.
        Assert.Throws<DomainException>(() => silo.DefinirParametro("TemperaturaCritica", 20, new ParametrosAnalise()));
        Assert.Empty(silo.Parametros);
    }

    [Fact]
    public void Chave_desconhecida_e_recusada()
    {
        var silo = NovoSilo();

        Assert.Throws<DomainException>(() => silo.DefinirParametro("CorDoSilo", 1, new ParametrosAnalise()));
    }

    [Fact]
    public void Remover_parametro_volta_ao_valor_do_tipo_de_grao()
    {
        var silo = NovoSilo();
        var doTipoGrao = new ParametrosAnalise();
        silo.DefinirParametro("DeltaVizinhos", 6, doTipoGrao);

        silo.RemoverParametro("DeltaVizinhos");

        Assert.Equal(4, silo.ParametrosEfectivos(doTipoGrao).DeltaVizinhos);
    }

    [Fact]
    public void Catalogo_cobre_todas_as_propriedades_de_ParametrosAnalise()
    {
        var propriedades = typeof(ParametrosAnalise).GetProperties().Select(p => p.Name).Order();

        Assert.Equal(propriedades.ToArray(), CatalogoParametros.Chaves.Order().ToArray());
    }
}
