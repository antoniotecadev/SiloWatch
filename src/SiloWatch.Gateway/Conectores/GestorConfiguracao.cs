using System.Text.Json;
using Microsoft.Extensions.Options;
using SiloWatch.Connectors;
using SiloWatch.Contracts;
using SiloWatch.Gateway.Servidor;

namespace SiloWatch.Gateway.Conectores;

/// <summary>Um conector pronto a ler, com a tradução "endereço → sensor".</summary>
public sealed record ConectorEmExecucao(
    Guid Id,
    string Nome,
    TipoConector Tipo,
    IConectorLeitura Conector,
    IReadOnlyDictionary<string, Guid> SensorPorEndereco)
{
    public IReadOnlyList<string> Enderecos { get; } = SensorPorEndereco.Keys.ToList();
}

/// <summary>
/// Mantém a configuração do gateway actualizada e os conectores criados.
///
/// - De N em N segundos pede a configuração à API. Se mudou, recria os conectores.
/// - Guarda uma cópia em disco (configuracao.json). Se o gateway arrancar sem internet,
///   usa essa cópia e continua a recolher: é isso que permite não perder leituras (RF-08).
/// </summary>
public sealed class GestorConfiguracao(
    IClienteServidor servidor,
    FabricaConectores fabrica,
    IOptionsMonitor<OpcoesGateway> opcoes,
    TimeProvider relogio,
    ILogger<GestorConfiguracao> log) : IAsyncDisposable
{
    private string? _jsonActual;
    private DateTimeOffset _ultimaTentativa = DateTimeOffset.MinValue;

    public ConfiguracaoGateway? Actual { get; private set; }
    public IReadOnlyList<ConectorEmExecucao> Conectores { get; private set; } = [];

    private string CaminhoCache => Path.Combine(opcoes.CurrentValue.PastaDados, "configuracao.json");

    /// <summary>Pede a configuração à API se já passou o intervalo (ou se forcar = true).</summary>
    public async Task ActualizarSeNecessarioAsync(CancellationToken ct, bool forcar = false)
    {
        var agora = relogio.GetUtcNow();
        var intervalo = TimeSpan.FromSeconds(opcoes.CurrentValue.IntervaloConfiguracaoSegundos);
        if (!forcar && Actual is not null && agora - _ultimaTentativa < intervalo)
            return;
        _ultimaTentativa = agora;

        try
        {
            var configuracao = await servidor.ObterConfiguracaoAsync(ct);
            await AplicarAsync(configuracao);
            await File.WriteAllTextAsync(CaminhoCache, _jsonActual, ct);
        }
        catch (ServidorIndisponivelException ex)
        {
            if (Actual is not null)
            {
                log.LogInformation("Não foi possível actualizar a configuração; continuo com a actual. ({Motivo})", ex.Message);
                return;
            }

            if (!File.Exists(CaminhoCache))
            {
                log.LogWarning("Sem configuração: a API não responde e não há cópia local. ({Motivo})", ex.Message);
                return;
            }

            log.LogWarning("A API não responde; uso a última configuração guardada em {Ficheiro}. ({Motivo})",
                CaminhoCache, ex.Message);
            var json = await File.ReadAllTextAsync(CaminhoCache, ct);
            var copia = JsonSerializer.Deserialize<ConfiguracaoGateway>(json, ApiGateway.OpcoesJson);
            if (copia is not null)
                await AplicarAsync(copia);
        }
    }

    private async Task AplicarAsync(ConfiguracaoGateway configuracao)
    {
        var json = JsonSerializer.Serialize(configuracao, ApiGateway.OpcoesJson);
        if (json == _jsonActual)
            return; // nada mudou: mantém os conectores (e as sessões OPC UA) abertos

        await FecharConectoresAsync();

        var conectores = new List<ConectorEmExecucao>();
        foreach (var c in configuracao.Conectores)
        {
            try
            {
                var porEndereco = c.Mapeamentos
                    .GroupBy(m => m.Endereco, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First().SensorId, StringComparer.OrdinalIgnoreCase);
                conectores.Add(new ConectorEmExecucao(c.Id, c.Nome, c.Tipo, fabrica.Criar(c), porEndereco));
            }
            catch (Exception ex) when (ex is FormatException or NotSupportedException or JsonException)
            {
                log.LogError("Conector '{Nome}' ignorado: {Erro}", c.Nome, ex.Message);
            }
        }

        Actual = configuracao;
        Conectores = conectores;
        _jsonActual = json;
        log.LogInformation("Configuração aplicada: {Gateway} ({Unidade}), {Conectores} conector(es) activo(s), {Sensores} sensores.",
            configuracao.Nome, configuracao.Unidade, conectores.Count, conectores.Sum(c => c.Enderecos.Count));
    }

    private async Task FecharConectoresAsync()
    {
        foreach (var c in Conectores)
            if (c.Conector is IAsyncDisposable descartavel)
                await descartavel.DisposeAsync();
        Conectores = [];
    }

    public async ValueTask DisposeAsync() => await FecharConectoresAsync();
}
