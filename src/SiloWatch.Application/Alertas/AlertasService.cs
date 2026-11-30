using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Application.Acesso;
using SiloWatch.Application.Eventos;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Alertas;

// Pedidos (quem faz a operação vem do token, nunca do corpo do pedido)
public sealed record ResolverAlertaPedido(TipoAccao Accao, string Descricao);

/// <summary>Filtro da lista: Abertos (por omissão) = tudo o que não está resolvido.</summary>
public enum FiltroEstadoAlerta { Abertos, Novo, Reconhecido, EmTratamento, Resolvido, Todos }

// Respostas
public sealed record AlertaResposta(
    Guid Id, Guid SiloId, string Silo, string Unidade, Guid SensorId, string Sensor,
    RegraAnalise Regra, string Titulo, CategoriaAlerta Categoria, SeveridadeAlerta Severidade, EstadoAlerta Estado,
    string Mensagem, double? Temperatura, double? VelocidadeGrausDia, double? DiasAteCritico, double? MediaVizinhos,
    DateTimeOffset CriadoEm, DateTimeOffset ActualizadoEm,
    string? ReconhecidoPor, DateTimeOffset? ReconhecidoEm,
    string? TratamentoPor, DateTimeOffset? TratamentoEm,
    string? ResolvidoPor, DateTimeOffset? ResolvidoEm,
    TipoAccao? Accao, string? AccaoDescricao,
    DateTimeOffset? CondicaoNormalDesde,
    DateTimeOffset? CriticoDesde = null, NivelEscalonamento NivelEscalonamento = NivelEscalonamento.Nenhum, DateTimeOffset? EscaladoEm = null);

public sealed record NotificacaoResposta(string Canal, string Destino, string Assunto, EstadoNotificacao Estado, string? Erro, DateTimeOffset EnviadaEm);

public sealed record AlertaDetalhe(AlertaResposta Alerta, IReadOnlyList<NotificacaoResposta> Notificacoes);

/// <summary>
/// Consultar alertas e mudar o seu estado (RF-19, RF-20, HU-06).
/// Convenção do projecto: null = não existe (404); DomainException = regra falhou (400).
/// A lista só mostra alertas das unidades a que o utilizador tem acesso (RF-35).
/// </summary>
public sealed class AlertasService(IAppDbContext db, TimeProvider relogio, ControloAcesso acesso, CanalEventos eventos)
{
    public const int LimiteMaximo = 500;

    public async Task<IReadOnlyList<AlertaResposta>> ListarAsync(
        FiltroEstadoAlerta? estado, Guid? unidadeId, Guid? siloId, CategoriaAlerta? categoria, int? limite, CancellationToken ct)
    {
        var consulta = Consulta();

        consulta = (estado ?? FiltroEstadoAlerta.Abertos) switch
        {
            FiltroEstadoAlerta.Abertos => consulta.Where(x => x.Alerta.Estado != EstadoAlerta.Resolvido),
            FiltroEstadoAlerta.Novo => consulta.Where(x => x.Alerta.Estado == EstadoAlerta.Novo),
            FiltroEstadoAlerta.Reconhecido => consulta.Where(x => x.Alerta.Estado == EstadoAlerta.Reconhecido),
            FiltroEstadoAlerta.EmTratamento => consulta.Where(x => x.Alerta.Estado == EstadoAlerta.EmTratamento),
            FiltroEstadoAlerta.Resolvido => consulta.Where(x => x.Alerta.Estado == EstadoAlerta.Resolvido),
            _ => consulta
        };
        if (unidadeId is not null) consulta = consulta.Where(x => x.UnidadeId == unidadeId);
        if (siloId is not null) consulta = consulta.Where(x => x.Alerta.SiloId == siloId);
        if (categoria is not null) consulta = consulta.Where(x => x.Alerta.Categoria == categoria);
        if (await acesso.UnidadesPermitidasAsync(ct) is { } permitidas)
        {
            var lista = permitidas.ToList();
            consulta = consulta.Where(x => lista.Contains(x.UnidadeId));
        }

        var linhas = await consulta
            .OrderByDescending(x => x.Alerta.Severidade)
            .ThenByDescending(x => x.Alerta.ActualizadoEm)
            .Take(Math.Clamp(limite ?? 100, 1, LimiteMaximo))
            .ToListAsync(ct);

        return linhas.Select(x => Resposta(x.Alerta, x.Silo, x.Unidade)).ToList();
    }

    public async Task<AlertaDetalhe?> ObterAsync(Guid alertaId, CancellationToken ct)
    {
        var linha = await Consulta().FirstOrDefaultAsync(x => x.Alerta.Id == alertaId, ct);
        if (linha is null)
            return null;

        var notificacoes = await db.Notificacoes.AsNoTracking()
            .Where(n => n.AlertaId == alertaId)
            .OrderBy(n => n.EnviadaEm)
            .Select(n => new NotificacaoResposta(n.Canal, n.Destino, n.Assunto, n.Estado, n.Erro, n.EnviadaEm))
            .ToListAsync(ct);

        return new AlertaDetalhe(Resposta(linha.Alerta, linha.Silo, linha.Unidade), notificacoes);
    }

    public Task<AlertaResposta?> ReconhecerAsync(Guid alertaId, string utilizador, CancellationToken ct) =>
        AlterarAsync(alertaId, a => a.Reconhecer(utilizador, relogio.GetUtcNow()), ct);

    public Task<AlertaResposta?> IniciarTratamentoAsync(Guid alertaId, string utilizador, CancellationToken ct) =>
        AlterarAsync(alertaId, a => a.IniciarTratamento(utilizador, relogio.GetUtcNow()), ct);

    public Task<AlertaResposta?> ResolverAsync(Guid alertaId, ResolverAlertaPedido pedido, string utilizador, CancellationToken ct) =>
        AlterarAsync(alertaId, a => a.Resolver(utilizador, pedido.Accao, pedido.Descricao, relogio.GetUtcNow()), ct);

    private async Task<AlertaResposta?> AlterarAsync(Guid alertaId, Action<Alerta> operacao, CancellationToken ct)
    {
        var alerta = await db.Alertas.FirstOrDefaultAsync(a => a.Id == alertaId, ct);
        if (alerta is null)
            return null;

        operacao(alerta);
        await db.SaveChangesAsync(ct);

        var linha = await Consulta().FirstAsync(x => x.Alerta.Id == alertaId, ct);
        eventos.Publicar(new EventoSiloWatch("alerta", linha.UnidadeId, alerta.SiloId, alerta.Id, alerta.Severidade.ToString(), relogio.GetUtcNow()));
        return Resposta(linha.Alerta, linha.Silo, linha.Unidade);
    }

    /// <summary>
    /// Classe com "init" (e não record com construtor) porque o EF Core só consegue continuar a filtrar
    /// e ordenar depois da projecção quando ela é feita com inicialização de membros.
    /// </summary>
    private sealed class Linha
    {
        public required Alerta Alerta { get; init; }
        public required string Silo { get; init; }
        public required Guid UnidadeId { get; init; }
        public required string Unidade { get; init; }
    }

    private IQueryable<Linha> Consulta() =>
        from a in db.Alertas.AsNoTracking()
        join s in db.Silos on a.SiloId equals s.Id
        join u in db.Unidades on s.UnidadeId equals u.Id
        select new Linha { Alerta = a, Silo = s.Codigo, UnidadeId = u.Id, Unidade = u.Nome };

    private static AlertaResposta Resposta(Alerta a, string silo, string unidade) =>
        new(a.Id, a.SiloId, silo, unidade, a.SensorId, a.Sensor,
            a.Regra, Notificacoes.NotificacaoService.Titulo(a.Regra), a.Categoria, a.Severidade, a.Estado,
            a.Mensagem, a.Temperatura, a.VelocidadeGrausDia, a.DiasAteCritico, a.MediaVizinhos,
            a.CriadoEm, a.ActualizadoEm, a.ReconhecidoPor, a.ReconhecidoEm, a.TratamentoPor, a.TratamentoEm,
            a.ResolvidoPor, a.ResolvidoEm, a.Accao, a.AccaoDescricao, a.CondicaoNormalDesde,
            a.CriticoDesde, a.NivelEscalonamento, a.EscaladoEm);
}
