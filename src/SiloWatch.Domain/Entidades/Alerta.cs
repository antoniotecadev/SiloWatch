using SiloWatch.Domain.Analise;
using SiloWatch.Domain.Comum;

namespace SiloWatch.Domain.Entidades;

/// <summary>
/// Alerta criado pelo motor de análise (RF-18), com ciclo de vida (RF-19, RN-09):
///
///   Novo → Reconhecido → Em tratamento → Resolvido
///
/// - Sem repetição (RN-10): enquanto estiver aberto, o mesmo sensor + regra actualiza este alerta
///   em vez de criar outro. Se a situação piorar, a severidade sobe (Atenção → Crítico) e volta a notificar.
/// - Só se resolve com uma acção registada (operador) ou com a condição normal durante 24 h (automático).
/// </summary>
public class Alerta
{
    public static readonly TimeSpan TempoNormalParaResolver = TimeSpan.FromHours(24);

    private Alerta() { }

    private Alerta(Guid siloId, ResultadoSensor sensor, Ocorrencia ocorrencia, DateTimeOffset agora)
    {
        Id = Guid.NewGuid();
        SiloId = siloId;
        SensorId = sensor.SensorId;
        Sensor = sensor.Endereco;
        Regra = ocorrencia.Regra;
        Categoria = ocorrencia.Categoria;
        Severidade = ocorrencia.Severidade;
        Estado = EstadoAlerta.Novo;
        CriadoEm = agora;
        ActualizarValores(sensor, ocorrencia, agora);
    }

    public static Alerta Abrir(Guid siloId, ResultadoSensor sensor, Ocorrencia ocorrencia, DateTimeOffset agora) =>
        new(siloId, sensor, ocorrencia, agora);

    public Guid Id { get; private set; }
    public Guid SiloId { get; private set; }
    public Guid SensorId { get; private set; }

    /// <summary>Endereço do sensor no momento do alerta (ex.: S3.C2.N4), para o alerta se ler sozinho.</summary>
    public string Sensor { get; private set; } = string.Empty;
    public RegraAnalise Regra { get; private set; }
    public CategoriaAlerta Categoria { get; private set; }
    public SeveridadeAlerta Severidade { get; private set; }
    public EstadoAlerta Estado { get; private set; }

    /// <summary>Explicação em linguagem simples (RF-18).</summary>
    public string Mensagem { get; private set; } = string.Empty;

    // Valores no momento da última actualização (o "ValoresJson" do documento, em colunas).
    public double? Temperatura { get; private set; }
    public double? VelocidadeGrausDia { get; private set; }
    public double? DiasAteCritico { get; private set; }
    public double? MediaVizinhos { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }
    public DateTimeOffset ActualizadoEm { get; private set; }

    public string? ReconhecidoPor { get; private set; }
    public DateTimeOffset? ReconhecidoEm { get; private set; }
    public string? TratamentoPor { get; private set; }
    public DateTimeOffset? TratamentoEm { get; private set; }
    public string? ResolvidoPor { get; private set; }
    public DateTimeOffset? ResolvidoEm { get; private set; }

    /// <summary>Acção registada ao resolver (RF-20). Vazio quando se resolveu sozinho.</summary>
    public TipoAccao? Accao { get; private set; }
    public string? AccaoDescricao { get; private set; }

    /// <summary>Desde quando a regra deixou de disparar. Ao fim de 24 h, o alerta resolve-se sozinho.</summary>
    public DateTimeOffset? CondicaoNormalDesde { get; private set; }

    /// <summary>A severidade da última notificação enviada; null = ainda não se notificou.</summary>
    public SeveridadeAlerta? SeveridadeNotificada { get; private set; }

    public bool Aberto => Estado != EstadoAlerta.Resolvido;

    /// <summary>Notifica-se quando o alerta nasce e quando a severidade sobe.</summary>
    public bool PrecisaNotificacao => Aberto && (SeveridadeNotificada is null || Severidade > SeveridadeNotificada);

    // ---------- Chamado pelo motor ----------

    /// <summary>A regra continua a disparar: actualiza valores e mensagem; a severidade só sobe.</summary>
    public void Actualizar(ResultadoSensor sensor, Ocorrencia ocorrencia, DateTimeOffset agora)
    {
        if (!Aberto) return;
        if (ocorrencia.Severidade > Severidade)
            Severidade = ocorrencia.Severidade;
        CondicaoNormalDesde = null;
        ActualizarValores(sensor, ocorrencia, agora);
    }

    /// <summary>A regra deixou de disparar. Ao fim de 24 h seguidas, resolve-se automaticamente (RN-09).</summary>
    public void RegistarCondicaoNormal(DateTimeOffset agora)
    {
        if (!Aberto) return;
        CondicaoNormalDesde ??= agora;
        if (agora - CondicaoNormalDesde.Value >= TempoNormalParaResolver)
        {
            Estado = EstadoAlerta.Resolvido;
            ResolvidoEm = agora;
            ResolvidoPor = "SiloWatch (automático)";
            AccaoDescricao = $"Condição normal desde {Formato.DataHoraLuanda(CondicaoNormalDesde.Value)} (24 h seguidas).";
            ActualizadoEm = agora;
        }
    }

    public void MarcarNotificado() => SeveridadeNotificada = Severidade;

    // ---------- Chamado pelas pessoas (RF-19) ----------

    public void Reconhecer(string utilizador, DateTimeOffset agora)
    {
        var quem = ValidarUtilizador(utilizador);
        if (Estado != EstadoAlerta.Novo)
            throw new DomainException($"Só um alerta novo pode ser reconhecido (este está {Descrever(Estado)}).");

        Estado = EstadoAlerta.Reconhecido;
        ReconhecidoPor = quem;
        ReconhecidoEm = agora;
        ActualizadoEm = agora;
    }

    public void IniciarTratamento(string utilizador, DateTimeOffset agora)
    {
        var quem = ValidarUtilizador(utilizador);
        if (Estado is not (EstadoAlerta.Novo or EstadoAlerta.Reconhecido))
            throw new DomainException($"Este alerta não pode passar a 'em tratamento' (está {Descrever(Estado)}).");

        // Quem começa a tratar também reconhece, se ninguém o tinha feito.
        if (Estado == EstadoAlerta.Novo)
        {
            ReconhecidoPor = quem;
            ReconhecidoEm = agora;
        }
        Estado = EstadoAlerta.EmTratamento;
        TratamentoPor = quem;
        TratamentoEm = agora;
        ActualizadoEm = agora;
    }

    /// <summary>RN-09: resolver exige a acção feita (tipo e descrição).</summary>
    public void Resolver(string utilizador, TipoAccao accao, string descricao, DateTimeOffset agora)
    {
        var quem = ValidarUtilizador(utilizador);
        if (!Aberto)
            throw new DomainException("Este alerta já está resolvido.");
        if (string.IsNullOrWhiteSpace(descricao))
            throw new DomainException("Para resolver um alerta é preciso descrever a acção feita (RN-09).");
        if (descricao.Trim().Length > 500)
            throw new DomainException("A descrição da acção não pode ter mais de 500 caracteres.");

        ReconhecidoPor ??= quem;
        ReconhecidoEm ??= agora;
        Estado = EstadoAlerta.Resolvido;
        ResolvidoPor = quem;
        ResolvidoEm = agora;
        Accao = accao;
        AccaoDescricao = descricao.Trim();
        ActualizadoEm = agora;
    }

    private void ActualizarValores(ResultadoSensor sensor, Ocorrencia ocorrencia, DateTimeOffset agora)
    {
        Mensagem = ocorrencia.Explicacao;
        Temperatura = sensor.Temperatura;
        VelocidadeGrausDia = sensor.VelocidadeGrausDia;
        DiasAteCritico = sensor.DiasAteCritico;
        MediaVizinhos = sensor.MediaVizinhos;
        ActualizadoEm = agora;
    }

    private static string ValidarUtilizador(string utilizador)
    {
        if (string.IsNullOrWhiteSpace(utilizador))
            throw new DomainException("Indique quem está a fazer a operação (utilizador).");
        if (utilizador.Trim().Length > 100)
            throw new DomainException("O nome do utilizador não pode ter mais de 100 caracteres.");
        return utilizador.Trim();
    }

    private static string Descrever(EstadoAlerta estado) => estado switch
    {
        EstadoAlerta.Novo => "novo",
        EstadoAlerta.Reconhecido => "reconhecido",
        EstadoAlerta.EmTratamento => "em tratamento",
        _ => "resolvido"
    };
}
