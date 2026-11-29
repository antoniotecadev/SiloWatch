using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Acesso;

/// <summary>
/// Quem está a fazer o pedido. Na API vem do token (JWT); num trabalho de fundo (motor de análise)
/// não há pessoa nenhuma, e conta como "sistema", que vê tudo.
/// </summary>
public interface IUtilizadorActual
{
    bool EhSistema { get; }
    Guid? Id { get; }
    string Nome { get; }
    PerfilUtilizador? Perfil { get; }
}

/// <summary>O pedido é sobre uma unidade a que este utilizador não tem acesso (HU-12). A API responde 403.</summary>
public sealed class AcessoNegadoException(string mensagem) : Exception(mensagem);

/// <summary>Os tipos de recurso que pertencem a uma unidade (directa ou indirectamente).</summary>
public enum Recurso { Cliente, Unidade, Silo, Sensor, Alerta, Gateway, Conector }

/// <summary>
/// Restringe os dados visíveis por unidade (RF-35, RNF-05: "em todas as rotas da API, não só no ecrã").
/// - Administrador e Técnico: todas as unidades.
/// - Director, Gestor e Operador: só as unidades em UtilizadoresUnidades.
/// Para um recurso que não existe, não lança nada: o serviço responde 404 a seguir.
/// </summary>
public sealed class ControloAcesso(IAppDbContext db, IUtilizadorActual utilizador)
{
    private IReadOnlySet<Guid>? _unidades;
    private bool _carregado;

    /// <summary>null = vê todas as unidades.</summary>
    public async Task<IReadOnlySet<Guid>?> UnidadesPermitidasAsync(CancellationToken ct)
    {
        if (_carregado)
            return _unidades;

        if (utilizador.EhSistema || utilizador.Perfil is { } p && UtilizadorUnidade.VeTodasAsUnidades(p))
            _unidades = null;
        else if (utilizador.Id is not { } id)
            _unidades = new HashSet<Guid>();
        else
            _unidades = (await db.UtilizadoresUnidades.AsNoTracking()
                    .Where(u => u.UtilizadorId == id)
                    .Select(u => u.UnidadeId)
                    .ToListAsync(ct))
                .ToHashSet();

        _carregado = true;
        return _unidades;
    }

    public async Task<bool> PodeVerUnidadeAsync(Guid unidadeId, CancellationToken ct) =>
        await UnidadesPermitidasAsync(ct) is not { } permitidas || permitidas.Contains(unidadeId);

    /// <summary>Lança AcessoNegadoException se o recurso existe e é de uma unidade sem acesso.</summary>
    public async Task GarantirAsync(Recurso recurso, Guid id, CancellationToken ct)
    {
        var permitidas = await UnidadesPermitidasAsync(ct);
        if (permitidas is null)
            return;

        if (recurso == Recurso.Cliente)
        {
            var unidadesDoCliente = await db.Unidades.Where(u => u.ClienteId == id).Select(u => u.Id).ToListAsync(ct);
            if (unidadesDoCliente.Count > 0 && !unidadesDoCliente.Any(permitidas.Contains))
                throw new AcessoNegadoException("Não tem acesso a este cliente.");
            return;
        }

        var unidade = await UnidadeDoRecursoAsync(recurso, id, ct);
        if (unidade is { } u && !permitidas.Contains(u))
            throw new AcessoNegadoException("Não tem acesso a esta unidade.");
    }

    private Task<Guid?> UnidadeDoRecursoAsync(Recurso recurso, Guid id, CancellationToken ct) => recurso switch
    {
        Recurso.Unidade => db.Unidades.Where(u => u.Id == id).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(ct),
        Recurso.Silo => db.Silos.Where(s => s.Id == id).Select(s => (Guid?)s.UnidadeId).FirstOrDefaultAsync(ct),
        Recurso.Sensor => (from s in db.Sensores
                           join c in db.Cabos on s.CaboId equals c.Id
                           join si in db.Silos on c.SiloId equals si.Id
                           where s.Id == id
                           select (Guid?)si.UnidadeId).FirstOrDefaultAsync(ct),
        Recurso.Alerta => (from a in db.Alertas
                           join si in db.Silos on a.SiloId equals si.Id
                           where a.Id == id
                           select (Guid?)si.UnidadeId).FirstOrDefaultAsync(ct),
        Recurso.Gateway => db.Gateways.Where(g => g.Id == id).Select(g => (Guid?)g.UnidadeId).FirstOrDefaultAsync(ct),
        Recurso.Conector => (from c in db.Conectores
                             join g in db.Gateways on c.GatewayId equals g.Id
                             where c.Id == id
                             select (Guid?)g.UnidadeId).FirstOrDefaultAsync(ct),
        _ => Task.FromResult<Guid?>(null)
    };
}
