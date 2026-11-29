using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SiloWatch.Domain.Entidades;
using SiloWatch.Infrastructure.Persistencia;

namespace SiloWatch.Infrastructure.Identidade;

/// <summary>
/// Um utilizador de cada perfil para a demonstração, todos com a mesma palavra-passe (Demo:PalavraPasse).
/// O Operador só vê Benguela: é com ele que se mostra o acesso por unidade (HU-12).
/// Só cria os que ainda não existem.
/// </summary>
public static class UtilizadoresDemonstracao
{
    public static async Task CarregarAsync(UserManager<Utilizador> utilizadores, SiloWatchDbContext db, string palavraPasse,
        TimeProvider relogio, ILogger logger, CancellationToken ct = default)
    {
        var benguela = await db.Unidades.Where(u => u.Nome == DadosDemonstracao.NomeUnidadeBenguela).Select(u => u.Id).FirstOrDefaultAsync(ct);
        var todas = await db.Unidades.Select(u => u.Id).ToListAsync(ct);
        if (benguela == Guid.Empty)
            return;

        var pessoas = new (string Email, string Nome, PerfilUtilizador Perfil, string? Telefone, List<Guid> Unidades)[]
        {
            ("admin@silowatch.local", "Administrador", PerfilUtilizador.Administrador, null, []),
            ("director@moagem-exemplo.ao", "Director da Moagem", PerfilUtilizador.Director, null, todas),
            ("gestor@moagem-exemplo.ao", "Gestor da Moagem", PerfilUtilizador.Gestor, "+244 900 000 001", todas),
            ("operador@moagem-exemplo.ao", "Operador de Benguela", PerfilUtilizador.Operador, "+244 900 000 002", [benguela]),
            ("tecnico@tecnimil-exemplo.ao", "Técnico TECNIMIL", PerfilUtilizador.Tecnico, null, [])
        };

        foreach (var p in pessoas)
        {
            if (await utilizadores.FindByEmailAsync(p.Email) is not null)
                continue;

            var u = new Utilizador
            {
                Id = Guid.NewGuid(), UserName = p.Email, Email = p.Email, EmailConfirmed = true,
                Nome = p.Nome, Perfil = p.Perfil, PhoneNumber = p.Telefone, Activo = true, CriadoEm = relogio.GetUtcNow()
            };
            var resultado = await utilizadores.CreateAsync(u, palavraPasse);
            if (!resultado.Succeeded)
            {
                logger.LogWarning("Utilizador de demonstração {Email} não criado: {Erros}", p.Email,
                    string.Join(" ", resultado.Errors.Select(e => e.Description)));
                continue;
            }

            if (!UtilizadorUnidade.VeTodasAsUnidades(p.Perfil))
                db.UtilizadoresUnidades.AddRange(p.Unidades.Select(id => new UtilizadorUnidade(u.Id, id)));
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Utilizador de demonstração criado: {Email} ({Perfil}).", p.Email, p.Perfil);
        }
    }
}
