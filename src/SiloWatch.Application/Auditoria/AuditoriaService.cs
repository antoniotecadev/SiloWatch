using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Auditoria;

public sealed record RegistoAuditoriaResposta(
    Guid Id, DateTimeOffset DataHora, string Utilizador, string? Perfil, string Entidade, string Alvo,
    AccaoAuditoria Accao, string? Campo, string? ValorAnterior, string? ValorNovo, Guid? SiloId);

/// <summary>
/// RF-36: consultar o registo de auditoria (quem mudou o quê e quando). As linhas são escritas sozinhas pelo
/// AuditoriaInterceptor da Infrastructure; aqui só se lê. Só o Administrador e o Técnico o vêem.
/// </summary>
public sealed class AuditoriaService(IAppDbContext db)
{
    public const int LimiteMaximo = 1000;

    public async Task<IReadOnlyList<RegistoAuditoriaResposta>> ListarAsync(
        DateTimeOffset? desde, DateTimeOffset? ate, Guid? siloId, string? entidade, string? utilizador, string? texto, int? limite,
        CancellationToken ct)
    {
        var consulta = db.RegistosAuditoria.AsNoTracking();
        if (desde is not null) consulta = consulta.Where(r => r.DataHora >= desde);
        if (ate is not null) consulta = consulta.Where(r => r.DataHora <= ate);
        if (siloId is not null) consulta = consulta.Where(r => r.SiloId == siloId);
        if (!string.IsNullOrWhiteSpace(entidade)) consulta = consulta.Where(r => r.Entidade == entidade);
        if (!string.IsNullOrWhiteSpace(utilizador)) consulta = consulta.Where(r => r.Utilizador.Contains(utilizador));
        if (!string.IsNullOrWhiteSpace(texto))
            consulta = consulta.Where(r => r.Alvo.Contains(texto) || (r.Campo != null && r.Campo.Contains(texto)));

        return await consulta
            .OrderByDescending(r => r.DataHora)
            .Take(Math.Clamp(limite ?? 200, 1, LimiteMaximo))
            .Select(r => new RegistoAuditoriaResposta(r.Id, r.DataHora, r.Utilizador, r.Perfil, r.Entidade, r.Alvo,
                r.Accao, r.Campo, r.ValorAnterior, r.ValorNovo, r.SiloId))
            .ToListAsync(ct);
    }

    /// <summary>Os tipos de alteração que existem (para o filtro do ecrã).</summary>
    public async Task<IReadOnlyList<string>> EntidadesAsync(CancellationToken ct) =>
        await db.RegistosAuditoria.AsNoTracking().Select(r => r.Entidade).Distinct().OrderBy(e => e).ToListAsync(ct);
}
