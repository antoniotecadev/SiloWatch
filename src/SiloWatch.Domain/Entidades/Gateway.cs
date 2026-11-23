using SiloWatch.Domain.Comum;

namespace SiloWatch.Domain.Entidades;

/// <summary>
/// Pequeno computador instalado na fábrica (RF-06, RF-08, RF-11). Executa os conectores, guarda as
/// leituras localmente e envia-as para o servidor central. Só faz ligações de saída (RNF-02).
/// </summary>
public class Gateway
{
    /// <summary>
    /// Sem contacto há mais do que isto, o gateway aparece como "sem ligação".
    /// O gateway contacta a API pelo menos de minuto a minuto (envio de leituras ou sinal de vida).
    /// </summary>
    public static readonly TimeSpan LimiteSemContacto = TimeSpan.FromMinutes(3);

    private Gateway() { }

    private Gateway(Guid unidadeId, string nome, DateTimeOffset criadoEm)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("O nome do gateway é obrigatório.");
        if (nome.Trim().Length > 100)
            throw new DomainException("O nome do gateway não pode ter mais de 100 caracteres.");

        Id = Guid.NewGuid();
        UnidadeId = unidadeId;
        Nome = nome.Trim();
        Activo = true;
        CriadoEm = criadoEm;
    }

    /// <summary>
    /// Cria um gateway e devolve a chave em claro. É a única vez que a chave existe fora do gateway:
    /// quem chama mostra-a ao técnico, que a copia para a configuração do gateway.
    /// </summary>
    public static (Gateway Gateway, string Chave) Criar(Guid unidadeId, string nome, DateTimeOffset agora)
    {
        var gateway = new Gateway(unidadeId, nome, agora);
        var chave = gateway.RegenerarChave();
        return (gateway, chave);
    }

    /// <summary>Cria um gateway com uma chave conhecida. Só para os dados de demonstração e para os testes.</summary>
    public static Gateway CriarComChave(Guid unidadeId, string nome, string chave, DateTimeOffset agora)
    {
        ChaveApi.Validar(chave);
        return new Gateway(unidadeId, nome, agora) { ChaveApiHash = ChaveApi.Hash(chave) };
    }

    public Guid Id { get; private set; }
    public Guid UnidadeId { get; private set; }
    public Unidade? Unidade { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public string ChaveApiHash { get; private set; } = string.Empty;

    /// <summary>Um gateway desactivado é recusado pela API, mesmo com a chave certa.</summary>
    public bool Activo { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }
    public DateTimeOffset? UltimoContactoEm { get; private set; }

    /// <summary>Quantas leituras o gateway disse ter por enviar no último contacto (HU-10).</summary>
    public int LeiturasPendentes { get; private set; }
    public List<Conector> Conectores { get; private set; } = [];

    /// <summary>Troca a chave. A antiga deixa de funcionar de imediato (revogação, RNF-05).</summary>
    public string RegenerarChave()
    {
        var chave = ChaveApi.Gerar();
        ChaveApiHash = ChaveApi.Hash(chave);
        return chave;
    }

    public void Activar() => Activo = true;

    public void Desactivar() => Activo = false;

    public void RegistarContacto(DateTimeOffset agora, int leiturasPendentes)
    {
        UltimoContactoEm = agora;
        LeiturasPendentes = Math.Max(0, leiturasPendentes);
    }

    public EstadoLigacao EstadoEm(DateTimeOffset agora) =>
        UltimoContactoEm is null ? EstadoLigacao.NuncaLigou
        : agora - UltimoContactoEm.Value <= LimiteSemContacto ? EstadoLigacao.Online
        : EstadoLigacao.SemLigacao;

    public Conector AdicionarConector(string nome, TipoConector tipo, string? configuracaoJson)
    {
        if (Conectores.Any(c => string.Equals(c.Nome, nome?.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new DomainException($"Este gateway já tem um conector chamado '{nome}'.");

        var conector = new Conector(Id, nome ?? string.Empty, tipo, configuracaoJson);
        Conectores.Add(conector);
        return conector;
    }
}
