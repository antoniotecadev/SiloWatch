using Microsoft.Extensions.Logging;
using Opc.Ua;
using Opc.Ua.Client;

namespace SiloWatch.Connectors.OpcUa;

/// <summary>
/// Lê valores de um servidor OPC UA (PLC S7-1500, WinCC, ou servidor de simulação).
///
/// Só leitura (RNF-01): este código usa apenas o serviço "Read" do OPC UA. Não existe nenhuma chamada a
/// "Write" nem a "Call" (métodos). Como defesa extra, o utilizador OPC UA configurado no servidor da
/// fábrica deve ter só permissões de leitura.
///
/// Endereços aceites (o "Endereco" do MapeamentoTag):
///   ns=3;s=Silo1.C1.N1                                   (índice de namespace + identificador)
///   nsu=http://empresa.com/silos;s=Silo1.C1.N1          (URI do namespace: não muda se o servidor reordenar)
/// </summary>
public sealed class OpcUaConector(OpcoesOpcUa opcoes, TimeProvider relogio, ILoggerFactory loggerFactory)
    : IConectorLeitura, IAsyncDisposable
{
    private readonly ILogger _log = loggerFactory.CreateLogger<OpcUaConector>();
    private readonly SemaphoreSlim _trinco = new(1, 1);
    private readonly TelemetriaOpcUa _telemetria = new(loggerFactory);
    private ISession? _sessao;

    public async Task<bool> TestarLigacaoAsync(CancellationToken ct)
    {
        try
        {
            var sessao = await ObterSessaoAsync(ct);
            return sessao.Connected;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogWarning(ex, "Teste de ligação OPC UA a {Url} falhou", opcoes.Url);
            return false;
        }
    }

    public async Task<IReadOnlyList<LeituraBruta>> LerAsync(IReadOnlyList<string> enderecos, CancellationToken ct)
    {
        if (enderecos.Count == 0)
            return [];

        var sessao = await ObterSessaoAsync(ct);

        // 1. Converter os endereços de texto em NodeIds. Um endereço mal escrito não deve impedir os outros.
        var validos = new List<(string Endereco, NodeId No)>(enderecos.Count);
        foreach (var endereco in enderecos)
        {
            try
            {
                var no = ExpandedNodeId.ToNodeId(ExpandedNodeId.Parse(endereco), sessao.NamespaceUris);
                if (no is null)
                    _log.LogWarning("Namespace desconhecido no endereço OPC UA {Endereco}", endereco);
                else
                    validos.Add((endereco, no));
            }
            catch (Exception ex) when (ex is ServiceResultException or ArgumentException or FormatException)
            {
                _log.LogWarning("Endereço OPC UA inválido: {Endereco} ({Erro})", endereco, ex.Message);
            }
        }

        // 2. Uma só chamada "Read" para todos os nós (é muito mais rápido do que um pedido por sensor).
        DataValueCollection valores;
        try
        {
            (valores, _) = await sessao.ReadValuesAsync(validos.Select(v => v.No).ToList(), ct);
        }
        catch (ServiceResultException)
        {
            await FecharSessaoAsync(); // a ligação caiu: na próxima recolha abrimos uma sessão nova
            throw;
        }

        // 3. Converter cada DataValue numa LeituraBruta.
        // Usamos a hora da recolha, não o SourceTimestamp do servidor: muitos servidores só mudam o
        // SourceTimestamp quando o valor muda, e um valor estável pareceria sempre a mesma leitura.
        var agora = relogio.GetUtcNow();
        var leituras = new List<LeituraBruta>(validos.Count);
        for (var i = 0; i < validos.Count; i++)
        {
            var valor = valores[i];
            if (StatusCode.IsBad(valor.StatusCode) || !TentarConverter(valor.Value, out var numero))
            {
                _log.LogDebug("Sem valor utilizável em {Endereco}: {Estado}", validos[i].Endereco, valor.StatusCode);
                continue;
            }

            var qualidade = StatusCode.IsGood(valor.StatusCode) ? QualidadeLeitura.Boa : QualidadeLeitura.Duvidosa;
            leituras.Add(new LeituraBruta(validos[i].Endereco, agora, numero, qualidade));
        }

        return leituras;
    }

    private static bool TentarConverter(object? valor, out double numero)
    {
        switch (valor)
        {
            case double d: numero = d; return true;
            case float f: numero = f; return true;
            case short or int or long or ushort or uint or ulong or byte or sbyte or decimal:
                numero = Convert.ToDouble(valor, System.Globalization.CultureInfo.InvariantCulture);
                return true;
            default:
                numero = 0;
                return false;
        }
    }

    /// <summary>Reutiliza a sessão aberta; abre uma nova se ainda não existir ou se tiver caído.</summary>
    private async Task<ISession> ObterSessaoAsync(CancellationToken ct)
    {
        await _trinco.WaitAsync(ct);
        try
        {
            if (_sessao is { Connected: true })
                return _sessao;

            await FecharSessaoSemTrincoAsync();
            _sessao = await AbrirSessaoAsync(ct);
            _log.LogInformation("Sessão OPC UA aberta em {Url}", opcoes.Url);
            return _sessao;
        }
        finally
        {
            _trinco.Release();
        }
    }

    private async Task<ISession> AbrirSessaoAsync(CancellationToken ct)
    {
        var configuracao = CriarConfiguracaoCliente();
        await configuracao.ValidateAsync(ApplicationType.Client, ct);

        if (opcoes.AceitarCertificadosNaoConfiaveis)
            configuracao.CertificateValidator.CertificateValidation += (_, e) => e.Accept = true;

        // Pergunta ao servidor que "portas de entrada" (endpoints) tem e escolhe uma
        // com ou sem segurança, conforme a configuração.
        var endpoint = await CoreClientUtils.SelectEndpointAsync(
            configuracao, opcoes.Url, opcoes.UsarSeguranca, _telemetria, ct);
        var endpointConfigurado = new ConfiguredEndpoint(null, endpoint, EndpointConfiguration.Create(configuracao));

        IUserIdentity identidade = string.IsNullOrEmpty(opcoes.Utilizador)
            ? new UserIdentity(new AnonymousIdentityToken())
            : new UserIdentity(opcoes.Utilizador, System.Text.Encoding.UTF8.GetBytes(opcoes.PalavraPasse ?? string.Empty));

        return await new DefaultSessionFactory(_telemetria).CreateAsync(
            configuracao, endpointConfigurado, updateBeforeConnect: false,
            sessionName: "SiloWatch Gateway", sessionTimeout: (uint)TimeSpan.FromMinutes(1).TotalMilliseconds,
            identity: identidade, preferredLocales: null, ct: ct);
    }

    private ApplicationConfiguration CriarConfiguracaoCliente()
    {
        CertificateTrustList Loja(string nome) =>
            new() { StoreType = CertificateStoreType.Directory, StorePath = Path.Combine(opcoes.PastaCertificados, nome) };

        return new ApplicationConfiguration
        {
            ApplicationName = "SiloWatch Gateway",
            ApplicationUri = $"urn:{System.Net.Dns.GetHostName()}:SiloWatch:Gateway",
            ApplicationType = ApplicationType.Client,
            SecurityConfiguration = new SecurityConfiguration
            {
                ApplicationCertificate = new CertificateIdentifier
                {
                    StoreType = CertificateStoreType.Directory,
                    StorePath = Path.Combine(opcoes.PastaCertificados, "proprio"),
                    SubjectName = "CN=SiloWatch Gateway, O=SiloWatch"
                },
                TrustedPeerCertificates = Loja("confiaveis"),
                TrustedIssuerCertificates = Loja("emissores"),
                RejectedCertificateStore = Loja("rejeitados"),
                AutoAcceptUntrustedCertificates = opcoes.AceitarCertificadosNaoConfiaveis
            },
            TransportQuotas = new TransportQuotas { OperationTimeout = opcoes.TimeoutSegundos * 1000 },
            ClientConfiguration = new ClientConfiguration { DefaultSessionTimeout = 60_000 }
        };
    }

    private async Task FecharSessaoAsync()
    {
        await _trinco.WaitAsync();
        try { await FecharSessaoSemTrincoAsync(); }
        finally { _trinco.Release(); }
    }

    private async Task FecharSessaoSemTrincoAsync()
    {
        if (_sessao is null)
            return;
        try { await _sessao.CloseAsync(); }
        catch (Exception ex) { _log.LogDebug(ex, "Erro ao fechar a sessão OPC UA (ignorado)"); }
        _sessao.Dispose();
        _sessao = null;
    }

    public async ValueTask DisposeAsync()
    {
        await FecharSessaoAsync();
        _trinco.Dispose();
    }

    /// <summary>A biblioteca OPC UA pede um "contexto de telemetria" para escrever os seus logs.</summary>
    private sealed class TelemetriaOpcUa(ILoggerFactory fabrica) : TelemetryContextBase(fabrica);
}
