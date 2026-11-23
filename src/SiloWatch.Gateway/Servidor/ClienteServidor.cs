using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using SiloWatch.Contracts;

namespace SiloWatch.Gateway.Servidor;

/// <summary>O que o gateway precisa da API. É uma interface para os testes poderem fingir o servidor.</summary>
public interface IClienteServidor
{
    Task<ConfiguracaoGateway> ObterConfiguracaoAsync(CancellationToken ct);
    Task<ResultadoIngestao> EnviarAsync(LoteLeituras lote, CancellationToken ct);
}

/// <summary>
/// Não foi possível falar com a API (sem internet, servidor em baixo, chave recusada...).
/// Para o gateway é sempre a mesma coisa: guardar e tentar mais tarde.
/// </summary>
public sealed class ServidorIndisponivelException(string mensagem, Exception? causa = null) : Exception(mensagem, causa);

/// <summary>
/// Cliente HTTP da API. Usa IHttpClientFactory (e não um HttpClient guardado para sempre) para que as
/// ligações sejam renovadas: se o IP do servidor mudar (DNS), o gateway acompanha.
/// </summary>
public sealed class ClienteServidor(IHttpClientFactory fabrica, IOptionsMonitor<OpcoesGateway> opcoes) : IClienteServidor
{
    public const string NomeCliente = "SiloWatchApi";

    public async Task<ConfiguracaoGateway> ObterConfiguracaoAsync(CancellationToken ct)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Get, ApiGateway.RotaConfiguracao);
        using var resposta = await EnviarPedidoAsync(pedido, ct);
        return await resposta.Content.ReadFromJsonAsync<ConfiguracaoGateway>(ApiGateway.OpcoesJson, ct)
            ?? throw new ServidorIndisponivelException("A API devolveu uma configuração vazia.");
    }

    public async Task<ResultadoIngestao> EnviarAsync(LoteLeituras lote, CancellationToken ct)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, ApiGateway.RotaLeituras)
        {
            Content = JsonContent.Create(lote, options: ApiGateway.OpcoesJson)
        };
        using var resposta = await EnviarPedidoAsync(pedido, ct);
        return await resposta.Content.ReadFromJsonAsync<ResultadoIngestao>(ApiGateway.OpcoesJson, ct)
            ?? throw new ServidorIndisponivelException("A API devolveu uma resposta vazia.");
    }

    private async Task<HttpResponseMessage> EnviarPedidoAsync(HttpRequestMessage pedido, CancellationToken ct)
    {
        var o = opcoes.CurrentValue;
        if (o.SimularSemLigacao)
            throw new ServidorIndisponivelException("Sem ligação (simulada: Gateway:SimularSemLigacao = true).");

        pedido.Headers.Add(ApiGateway.CabecalhoChave, o.ChaveApi);
        var http = fabrica.CreateClient(NomeCliente);

        HttpResponseMessage resposta;
        try
        {
            resposta = await http.SendAsync(pedido, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new ServidorIndisponivelException($"Não foi possível contactar {http.BaseAddress}: {ex.Message}", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new ServidorIndisponivelException("A API não respondeu a tempo.", ex);
        }

        if (resposta.IsSuccessStatusCode)
            return resposta;

        var corpo = await resposta.Content.ReadAsStringAsync(ct);
        resposta.Dispose();
        throw resposta.StatusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new ServidorIndisponivelException(
                "A API recusou a chave deste gateway (401). Confirme Gateway:ChaveApi ou se o gateway foi desactivado."),
            HttpStatusCode.NotFound => new ServidorIndisponivelException(
                $"A API em {pedido.RequestUri} respondeu 404. Confirme Gateway:UrlServidor e se a API está actualizada (semana 2 ou mais recente)."),
            _ => new ServidorIndisponivelException($"A API respondeu {(int)resposta.StatusCode}: {corpo}")
        };
    }
}
