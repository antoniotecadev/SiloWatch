using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using SiloWatch.Connectors;
using SiloWatch.Contracts;
using SiloWatch.Gateway.Conectores;
using SiloWatch.Gateway.Trabalho;
using Microsoft.Extensions.Options;

namespace SiloWatch.Gateway.Tests;

/// <summary>
/// Os testes que provam o RF-08, o RNF-06 e o RNF-07: sem internet nada se perde, e reenviar não duplica.
/// </summary>
public sealed class StoreAndForwardTests : IDisposable
{
    private readonly RelogioFixo _relogio = new(Leituras.Inicio);
    private readonly BufferTemporario _temp;
    private readonly ServidorFalso _servidor = new();

    public StoreAndForwardTests() => _temp = new BufferTemporario(_relogio);

    public void Dispose() => _temp.Dispose();

    private ServicoEnvio Envio(int tamanhoLote = 500) => new(
        _temp.Buffer, _servidor, new MonitorFixo<OpcoesGateway>(Leituras.Opcoes(_temp.Pasta, tamanhoLote)),
        NullLogger<ServicoEnvio>.Instance);

    // ---------- Buffer ----------

    [Fact]
    public async Task Buffer_ignora_a_mesma_leitura_guardada_duas_vezes()
    {
        var serie = Leituras.Serie(Guid.NewGuid(), 3);

        Assert.Equal(3, await _temp.Buffer.GuardarAsync(serie));
        Assert.Equal(0, await _temp.Buffer.GuardarAsync(serie));
        Assert.Equal(3, await _temp.Buffer.ContarAsync());
    }

    [Fact]
    public async Task Buffer_devolve_as_leituras_mais_antigas_primeiro()
    {
        var serie = Leituras.Serie(Guid.NewGuid(), 4);
        await _temp.Buffer.GuardarAsync([serie[3], serie[1]]);
        await _temp.Buffer.GuardarAsync([serie[0], serie[2]]);

        var lote = await _temp.Buffer.ObterLoteAsync(10);

        Assert.Equal(serie.Select(s => s.DataHora), lote.Select(l => l.Leitura.DataHora));
    }

    [Fact]
    public async Task Buffer_descarta_leituras_mais_antigas_do_que_a_retencao()
    {
        await _temp.Buffer.GuardarAsync(Leituras.Serie(Guid.NewGuid(), 3));
        _relogio.Avancar(TimeSpan.FromDays(31));

        var descartadas = await _temp.Buffer.RemoverAntigasAsync(TimeSpan.FromDays(30));

        Assert.Equal(3, descartadas);
        Assert.Equal(0, await _temp.Buffer.ContarAsync());
    }

    // ---------- Envio ----------

    [Fact]
    public async Task Sem_ligacao_nada_e_apagado_do_buffer()
    {
        await _temp.Buffer.GuardarAsync(Leituras.Serie(Guid.NewGuid(), 5));
        _servidor.Ligado = false;

        var resultado = await Envio().EnviarPendentesAsync(CancellationToken.None);

        Assert.False(resultado.Ligado);
        Assert.Equal(5, await _temp.Buffer.ContarAsync());
    }

    [Fact]
    public async Task Com_ligacao_o_buffer_esvazia_em_lotes_e_por_ordem()
    {
        var serie = Leituras.Serie(Guid.NewGuid(), 5);
        await _temp.Buffer.GuardarAsync(serie);

        var resultado = await Envio(tamanhoLote: 2).EnviarPendentesAsync(CancellationToken.None);

        Assert.True(resultado.Ligado);
        Assert.Equal(5, resultado.Enviadas);
        Assert.Equal(0, await _temp.Buffer.ContarAsync());
        Assert.Equal([2, 2, 1], _servidor.Lotes.Select(l => l.Leituras.Count));
        Assert.Equal(serie.Select(s => s.DataHora), _servidor.Lotes.SelectMany(l => l.Leituras).Select(l => l.DataHora));
        Assert.Equal([3, 1, 0], _servidor.Lotes.Select(l => l.LeiturasPendentes)); // o servidor sabe quanto falta
    }

    [Fact]
    public async Task Se_a_ligacao_cair_a_meio_o_resto_fica_guardado_e_segue_depois()
    {
        await _temp.Buffer.GuardarAsync(Leituras.Serie(Guid.NewGuid(), 5));
        _servidor.CairDepoisDeLotes = 1;

        var primeira = await Envio(tamanhoLote: 2).EnviarPendentesAsync(CancellationToken.None);
        Assert.Equal(2, primeira.Enviadas);
        Assert.False(primeira.Ligado);
        Assert.Equal(3, await _temp.Buffer.ContarAsync());

        _servidor.CairDepoisDeLotes = int.MaxValue; // a internet voltou
        await Envio(tamanhoLote: 2).EnviarPendentesAsync(CancellationToken.None);

        Assert.Equal(0, await _temp.Buffer.ContarAsync());
        Assert.Equal(5, _servidor.Gravadas.Count);
        Assert.Equal(0, _servidor.Duplicadas);
    }

    [Fact]
    public async Task Se_a_resposta_se_perder_o_lote_e_reenviado_sem_duplicar()
    {
        await _temp.Buffer.GuardarAsync(Leituras.Serie(Guid.NewGuid(), 3));
        _servidor.PerderResposta = true;

        await Envio().EnviarPendentesAsync(CancellationToken.None);
        Assert.Equal(3, await _temp.Buffer.ContarAsync()); // o gateway não sabe se chegou: guarda

        _servidor.PerderResposta = false;
        await Envio().EnviarPendentesAsync(CancellationToken.None);

        Assert.Equal(0, await _temp.Buffer.ContarAsync());
        Assert.Equal(3, _servidor.Gravadas.Count); // nada duplicado no servidor
        Assert.Equal(3, _servidor.Duplicadas);     // o reenvio foi reconhecido
    }

    // ---------- Recolha e configuração ----------

    private static ConfiguracaoGateway ConfiguracaoComSimulador(params Guid[] sensores) => new(
        Guid.NewGuid(), "Gateway teste", "Unidade teste",
        [
            new ConfiguracaoConector(Guid.NewGuid(), "Simulador", TipoConector.Simulador,
                JsonDocument.Parse("{}").RootElement,
                sensores.Select((id, i) => new ConfiguracaoMapeamento(id, $"S1.C1.N{i + 1}", "S1", 1, i + 1)).ToList())
        ]);

    private GestorConfiguracao Gestor()
    {
        var opcoes = Leituras.Opcoes(_temp.Pasta);
        return new GestorConfiguracao(
            _servidor,
            new FabricaConectores(_relogio, NullLoggerFactory.Instance, Options.Create(opcoes)),
            new MonitorFixo<OpcoesGateway>(opcoes),
            _relogio,
            NullLogger<GestorConfiguracao>.Instance);
    }

    [Fact]
    public async Task Recolha_traduz_enderecos_em_sensores_e_guarda_no_buffer()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        _servidor.Configuracao = ConfiguracaoComSimulador(a, b);
        var recolha = new ServicoRecolha(Gestor(), _temp.Buffer, NullLogger<ServicoRecolha>.Instance);

        var novas = await recolha.RecolherAsync(CancellationToken.None);

        Assert.Equal(2, novas);
        var lote = await _temp.Buffer.ObterLoteAsync(10);
        Assert.Equal(new[] { a, b }.Order(), lote.Select(l => l.Leitura.SensorId).Order());
        Assert.All(lote, l => Assert.Equal(Leituras.Inicio, l.Leitura.DataHora));
    }

    [Fact]
    public async Task Gateway_que_arranca_sem_internet_usa_a_ultima_configuracao_guardada()
    {
        _servidor.Configuracao = ConfiguracaoComSimulador(Guid.NewGuid());
        await using (var primeiro = Gestor())
            await primeiro.ActualizarSeNecessarioAsync(CancellationToken.None); // grava configuracao.json

        _servidor.Ligado = false; // reinício do gateway, já sem internet
        await using var segundo = Gestor();
        var recolha = new ServicoRecolha(segundo, _temp.Buffer, NullLogger<ServicoRecolha>.Instance);

        var novas = await recolha.RecolherAsync(CancellationToken.None);

        Assert.Single(segundo.Conectores);
        Assert.Equal(1, novas); // continua a recolher para o buffer
    }
}
