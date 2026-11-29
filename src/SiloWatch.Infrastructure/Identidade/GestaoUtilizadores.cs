using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Notificacoes;
using SiloWatch.Application.Utilizadores;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;
using SiloWatch.Infrastructure.Persistencia;

namespace SiloWatch.Infrastructure.Identidade;

/// <summary>Utilizadores sobre o ASP.NET Core Identity (UserManager trata do hash e do bloqueio).</summary>
internal sealed class GestaoUtilizadores(UserManager<Utilizador> utilizadores, SiloWatchDbContext db, TimeProvider relogio)
    : IGestaoUtilizadores, IDirectorioUtilizadores
{
    public async Task<UtilizadorResposta?> VerificarCredenciaisAsync(string email, string palavraPasse, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(palavraPasse))
            return null;

        var u = await utilizadores.FindByEmailAsync(email.Trim());
        if (u is null || !u.Activo)
            return null;

        // Bloqueio (RNF-04): 5 tentativas erradas bloqueiam a conta durante 15 minutos.
        if (await utilizadores.IsLockedOutAsync(u))
            throw new DomainException("Conta bloqueada temporariamente por tentativas falhadas. Tente daqui a 15 minutos.");

        if (!await utilizadores.CheckPasswordAsync(u, palavraPasse))
        {
            await utilizadores.AccessFailedAsync(u);
            return null;
        }

        await utilizadores.ResetAccessFailedCountAsync(u);
        return await RespostaAsync(u, ct);
    }

    public async Task<UtilizadorResposta?> ObterAsync(Guid id, CancellationToken ct)
    {
        var u = await utilizadores.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return u is null ? null : await RespostaAsync(u, ct);
    }

    public async Task<IReadOnlyList<UtilizadorResposta>> ListarAsync(CancellationToken ct)
    {
        var lista = await utilizadores.Users.AsNoTracking().OrderBy(u => u.Nome).ToListAsync(ct);
        var unidades = await UnidadesPorUtilizadorAsync(lista.Select(u => u.Id).ToList(), ct);
        return lista.Select(u => Resposta(u, unidades.GetValueOrDefault(u.Id, []))).ToList();
    }

    public async Task<UtilizadorResposta> CriarAsync(CriarUtilizadorPedido pedido, CancellationToken ct)
    {
        var nome = ValidarNome(pedido.Nome);
        var unidades = await ValidarUnidadesAsync(pedido.Perfil, pedido.Unidades, ct);
        var email = pedido.Email?.Trim() ?? string.Empty;

        var u = new Utilizador
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Nome = nome,
            Perfil = pedido.Perfil,
            PhoneNumber = string.IsNullOrWhiteSpace(pedido.Telefone) ? null : pedido.Telefone.Trim(),
            Activo = true,
            CriadoEm = relogio.GetUtcNow()
        };
        Verificar(await utilizadores.CreateAsync(u, pedido.PalavraPasse ?? string.Empty));

        db.UtilizadoresUnidades.AddRange(unidades.Select(id => new UtilizadorUnidade(u.Id, id)));
        await db.SaveChangesAsync(ct);
        return await RespostaAsync(u, ct);
    }

    public async Task<UtilizadorResposta?> ActualizarAsync(Guid id, ActualizarUtilizadorPedido pedido, CancellationToken ct)
    {
        var u = await utilizadores.FindByIdAsync(id.ToString());
        if (u is null)
            return null;

        u.Nome = ValidarNome(pedido.Nome);
        u.Perfil = pedido.Perfil;
        u.PhoneNumber = string.IsNullOrWhiteSpace(pedido.Telefone) ? null : pedido.Telefone.Trim();
        u.Activo = pedido.Activo;
        var unidades = await ValidarUnidadesAsync(pedido.Perfil, pedido.Unidades, ct);
        Verificar(await utilizadores.UpdateAsync(u));

        var actuais = await db.UtilizadoresUnidades.Where(x => x.UtilizadorId == id).ToListAsync(ct);
        db.UtilizadoresUnidades.RemoveRange(actuais);
        db.UtilizadoresUnidades.AddRange(unidades.Select(unidadeId => new UtilizadorUnidade(id, unidadeId)));
        await db.SaveChangesAsync(ct);
        return await RespostaAsync(u, ct);
    }

    public async Task<bool> MudarPalavraPasseAsync(Guid id, string novaPalavraPasse, CancellationToken ct)
    {
        var u = await utilizadores.FindByIdAsync(id.ToString());
        if (u is null)
            return false;

        // Validar antes de apagar a antiga, para não deixar a conta sem palavra-passe.
        foreach (var validador in utilizadores.PasswordValidators)
            Verificar(await validador.ValidateAsync(utilizadores, u, novaPalavraPasse ?? string.Empty));
        Verificar(await utilizadores.RemovePasswordAsync(u));
        Verificar(await utilizadores.AddPasswordAsync(u, novaPalavraPasse!));
        await utilizadores.SetLockoutEndDateAsync(u, null);
        return true;
    }

    // ---------- IDirectorioUtilizadores (para as notificações) ----------

    public async Task<IReadOnlyList<Destinatario>> DestinatariosAsync(Guid unidadeId, IReadOnlyCollection<PerfilUtilizador> perfis, CancellationToken ct)
    {
        var perfisLista = perfis.ToList();
        var veemTudo = new[] { PerfilUtilizador.Administrador, PerfilUtilizador.Tecnico };

        return await db.Users.AsNoTracking()
            .Where(u => u.Activo && perfisLista.Contains(u.Perfil))
            .Where(u => veemTudo.Contains(u.Perfil) ||
                        db.UtilizadoresUnidades.Any(x => x.UtilizadorId == u.Id && x.UnidadeId == unidadeId))
            .OrderBy(u => u.Nome)
            .Select(u => new Destinatario { Nome = u.Nome, Perfil = u.Perfil, Email = u.Email, Telefone = u.PhoneNumber })
            .ToListAsync(ct);
    }

    // ---------- Interno ----------

    private static string ValidarNome(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("O nome do utilizador é obrigatório.");
        if (nome.Trim().Length > 100)
            throw new DomainException("O nome do utilizador não pode ter mais de 100 caracteres.");
        return nome.Trim();
    }

    /// <summary>O Administrador e o Técnico vêem tudo, por isso não guardam unidades.</summary>
    private async Task<List<Guid>> ValidarUnidadesAsync(PerfilUtilizador perfil, IReadOnlyList<Guid>? pedidas, CancellationToken ct)
    {
        if (UtilizadorUnidade.VeTodasAsUnidades(perfil))
            return [];

        var ids = (pedidas ?? []).Distinct().ToList();
        if (ids.Count == 0)
            throw new DomainException($"Um utilizador com o perfil {perfil} precisa de pelo menos uma unidade.");

        var existentes = await db.Unidades.Where(u => ids.Contains(u.Id)).Select(u => u.Id).ToListAsync(ct);
        if (existentes.Count != ids.Count)
            throw new DomainException("Uma ou mais unidades não existem.");
        return ids;
    }

    private static void Verificar(IdentityResult resultado)
    {
        if (!resultado.Succeeded)
            throw new DomainException(string.Join(" ", resultado.Errors.Select(e => e.Description)));
    }

    private async Task<Dictionary<Guid, List<UnidadeAcesso>>> UnidadesPorUtilizadorAsync(List<Guid> ids, CancellationToken ct) =>
        (await (from x in db.UtilizadoresUnidades.AsNoTracking()
                join un in db.Unidades on x.UnidadeId equals un.Id
                where ids.Contains(x.UtilizadorId)
                orderby un.Nome
                select new { x.UtilizadorId, Unidade = new UnidadeAcesso(un.Id, un.Nome) })
            .ToListAsync(ct))
        .GroupBy(x => x.UtilizadorId)
        .ToDictionary(g => g.Key, g => g.Select(x => x.Unidade).ToList());

    private async Task<UtilizadorResposta> RespostaAsync(Utilizador u, CancellationToken ct)
    {
        var unidades = UtilizadorUnidade.VeTodasAsUnidades(u.Perfil)
            ? await db.Unidades.AsNoTracking().OrderBy(x => x.Nome).Select(x => new UnidadeAcesso(x.Id, x.Nome)).ToListAsync(ct)
            : (await UnidadesPorUtilizadorAsync([u.Id], ct)).GetValueOrDefault(u.Id, []);
        return Resposta(u, unidades);
    }

    private static UtilizadorResposta Resposta(Utilizador u, List<UnidadeAcesso> unidades) =>
        new(u.Id, u.Nome, u.Email ?? string.Empty, u.Perfil, u.PhoneNumber, u.Activo,
            UtilizadorUnidade.VeTodasAsUnidades(u.Perfil), unidades);
}

/// <summary>Mensagens do Identity em português (as de origem estão em inglês).</summary>
internal sealed class DescritorErrosPortugues : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) =>
        new() { Code = nameof(PasswordTooShort), Description = $"A palavra-passe tem de ter pelo menos {length} caracteres." };
    public override IdentityError PasswordRequiresDigit() =>
        new() { Code = nameof(PasswordRequiresDigit), Description = "A palavra-passe tem de ter pelo menos um número." };
    public override IdentityError PasswordRequiresUpper() =>
        new() { Code = nameof(PasswordRequiresUpper), Description = "A palavra-passe tem de ter pelo menos uma letra maiúscula." };
    public override IdentityError PasswordRequiresLower() =>
        new() { Code = nameof(PasswordRequiresLower), Description = "A palavra-passe tem de ter pelo menos uma letra minúscula." };
    public override IdentityError PasswordRequiresNonAlphanumeric() =>
        new() { Code = nameof(PasswordRequiresNonAlphanumeric), Description = "A palavra-passe tem de ter pelo menos um símbolo (ex.: ! ou #)." };
    public override IdentityError DuplicateEmail(string email) =>
        new() { Code = nameof(DuplicateEmail), Description = $"Já existe um utilizador com o email {email}." };
    public override IdentityError DuplicateUserName(string userName) =>
        new() { Code = nameof(DuplicateUserName), Description = $"Já existe um utilizador com o email {userName}." };
    public override IdentityError InvalidEmail(string? email) =>
        new() { Code = nameof(InvalidEmail), Description = $"O email '{email}' não é válido." };
    public override IdentityError InvalidUserName(string? userName) =>
        new() { Code = nameof(InvalidUserName), Description = $"O email '{userName}' não é válido." };
}
