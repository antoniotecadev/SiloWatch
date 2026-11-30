namespace SiloWatch.Domain.Entidades;

public enum AccaoAuditoria { Criado, Alterado, Removido }

/// <summary>
/// RF-36: uma alteração de parâmetros ou de configuração — quem, quando, o quê, o valor antes e depois.
/// Só se acrescentam linhas: nunca se alteram nem se apagam. Palavras-passe e chaves nunca ficam aqui
/// (só a indicação de que mudaram).
/// </summary>
public class RegistoAuditoria
{
    public const int TamanhoMaximoValor = 1000;

    private RegistoAuditoria() { }

    public RegistoAuditoria(DateTimeOffset dataHora, Guid? utilizadorId, string utilizador, string? perfil,
        string entidade, string entidadeId, string alvo, AccaoAuditoria accao, string? campo,
        string? valorAnterior, string? valorNovo, Guid? siloId)
    {
        Id = Guid.NewGuid();
        DataHora = dataHora;
        UtilizadorId = utilizadorId;
        Utilizador = Cortar(utilizador, 100)!;
        Perfil = perfil;
        Entidade = Cortar(entidade, 50)!;
        EntidadeId = Cortar(entidadeId, 100)!;
        Alvo = Cortar(alvo, 200)!;
        Accao = accao;
        Campo = Cortar(campo, 100);
        ValorAnterior = Cortar(valorAnterior, TamanhoMaximoValor);
        ValorNovo = Cortar(valorNovo, TamanhoMaximoValor);
        SiloId = siloId;
    }

    public Guid Id { get; private set; }
    public DateTimeOffset DataHora { get; private set; }

    /// <summary>Null quando foi o próprio sistema (dados de demonstração, trabalhos de fundo).</summary>
    public Guid? UtilizadorId { get; private set; }
    public string Utilizador { get; private set; } = string.Empty;
    public string? Perfil { get; private set; }

    /// <summary>Tipo do que mudou (ex.: "Parâmetro do silo", "Conector", "Utilizador").</summary>
    public string Entidade { get; private set; } = string.Empty;
    public string EntidadeId { get; private set; } = string.Empty;

    /// <summary>O que mudou, em palavras (ex.: "Silo S3 · TemperaturaCritica", "Conector Simulador").</summary>
    public string Alvo { get; private set; } = string.Empty;
    public AccaoAuditoria Accao { get; private set; }
    public string? Campo { get; private set; }
    public string? ValorAnterior { get; private set; }
    public string? ValorNovo { get; private set; }

    /// <summary>O silo a que a alteração diz respeito, quando há um (para ver o histórico de um silo).</summary>
    public Guid? SiloId { get; private set; }

    private static string? Cortar(string? texto, int maximo) =>
        texto is null ? null : texto.Length <= maximo ? texto : texto[..(maximo - 1)] + "…";
}
