using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SiloWatch.Application.Acesso;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;
using SiloWatch.Infrastructure.Identidade;

namespace SiloWatch.Infrastructure.Persistencia;

/// <summary>
/// RF-36: auditoria automática. Antes de cada gravação, olha para o que mudou nas entidades de parâmetros e
/// configuração e acrescenta um RegistoAuditoria por alteração (quem, quando, valor antes e depois).
/// Por estar no momento da gravação, nenhum endpoint se pode "esquecer" de auditar.
///
/// Auditado: parâmetros por silo, clientes, unidades, silos, tipos de grão, gateways, conectores, mapeamentos,
/// utilizadores e os seus acessos, entradas e saídas de grão. Não auditado (tem registo próprio ou é volume):
/// leituras, análises, alertas, notificações, meteorologia, decisões de arejamento.
/// </summary>
internal sealed partial class AuditoriaInterceptor(IUtilizadorActual utilizador, TimeProvider relogio) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData dados, InterceptionResult<int> resultado)
    {
        if (dados.Context is SiloWatchDbContext db) Registar(db);
        return resultado;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData dados, InterceptionResult<int> resultado,
        CancellationToken ct = default)
    {
        if (dados.Context is SiloWatchDbContext db) Registar(db);
        return ValueTask.FromResult(resultado);
    }

    private void Registar(SiloWatchDbContext db)
    {
        db.ChangeTracker.DetectChanges();
        var entradas = db.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();
        if (entradas.Count == 0)
            return;

        var agora = relogio.GetUtcNow();
        var quem = utilizador.EhSistema ? "SiloWatch (sistema)" : utilizador.Nome;
        var perfil = utilizador.EhSistema ? null : utilizador.Perfil?.ToString();
        var registos = new List<RegistoAuditoria>();

        void Novo(string entidade, object id, string alvo, AccaoAuditoria accao, string? campo, string? antes, string? depois, Guid? silo = null) =>
            registos.Add(new RegistoAuditoria(agora, utilizador.EhSistema ? null : utilizador.Id, quem, perfil,
                entidade, Convert.ToString(id, CultureInfo.InvariantCulture) ?? "", alvo, accao, campo, antes, depois, silo));

        foreach (var e in entradas)
        {
            switch (e.Entity)
            {
                case ParametroSilo p:
                    var alvoParametro = $"Silo {CodigoSilo(db, p.SiloId)} · {p.Chave}";
                    if (e.State == EntityState.Added) Novo("Parâmetro do silo", $"{p.SiloId}/{p.Chave}", alvoParametro, AccaoAuditoria.Criado, p.Chave, null, Valor(p.Valor), p.SiloId);
                    else if (e.State == EntityState.Deleted) Novo("Parâmetro do silo", $"{p.SiloId}/{p.Chave}", alvoParametro, AccaoAuditoria.Removido, p.Chave, Valor(Original<double>(e, nameof(p.Valor))), "(volta ao do tipo de grão)", p.SiloId);
                    else if (Mudou(e, nameof(p.Valor)))
                        Novo("Parâmetro do silo", $"{p.SiloId}/{p.Chave}", alvoParametro, AccaoAuditoria.Alterado, p.Chave,
                            Valor(Original<double>(e, nameof(p.Valor))), Valor(p.Valor), p.SiloId);
                    break;

                case Cliente c:
                    Generico(e, "Cliente", c.Id, $"Cliente {c.Nome}", null, nameof(c.Nome), nameof(c.Nif), nameof(c.Contacto));
                    break;
                case Unidade u:
                    Generico(e, "Unidade", u.Id, $"Unidade {u.Nome}", null, nameof(u.Nome), nameof(u.Localidade));
                    break;
                case TipoGrao t:
                    Generico(e, "Tipo de grão", t.Id, $"Tipo de grão {t.Nome}", null, nameof(t.Nome));
                    break;
                case Silo s:
                    if (e.State == EntityState.Added)
                        Novo("Silo", s.Id, $"Silo {s.Codigo}", AccaoAuditoria.Criado, null, null,
                            $"{Valor((double)s.CapacidadeToneladas)} t, {s.Tipo}, {Valor(s.AlturaMetros)} m, {s.Cabos.Count} cabos × {s.Cabos.FirstOrDefault()?.Sensores.Count ?? 0} sensores", s.Id);
                    break;

                case Gateway g:
                    if (e.State == EntityState.Added) Novo("Gateway", g.Id, $"Gateway {g.Nome}", AccaoAuditoria.Criado, null, null, g.Nome);
                    else if (e.State == EntityState.Modified)
                    {
                        Alteracoes(e, "Gateway", g.Id.ToString(), $"Gateway {g.Nome}", null, nameof(g.Nome), nameof(g.Activo));
                        if (Mudou(e, nameof(g.ChaveApiHash)))
                            Novo("Gateway", g.Id, $"Gateway {g.Nome}", AccaoAuditoria.Alterado, "Chave", "(anterior revogada)", "(chave nova gerada)");
                    }
                    break;

                case Conector k:
                    var alvoConector = $"Conector {k.Nome}";
                    if (e.State == EntityState.Added) Novo("Conector", k.Id, alvoConector, AccaoAuditoria.Criado, null, null, $"{k.Tipo} · {Ocultar(k.ConfiguracaoJson)}");
                    else if (e.State == EntityState.Deleted) Novo("Conector", k.Id, alvoConector, AccaoAuditoria.Removido, null, k.Nome, null);
                    else Alteracoes(e, "Conector", k.Id.ToString(), alvoConector, null, nameof(k.Nome), nameof(k.Activo), nameof(k.ConfiguracaoJson));
                    break;

                case Utilizador pessoa:
                    var alvoPessoa = $"Utilizador {pessoa.Email}";
                    if (e.State == EntityState.Added) Novo("Utilizador", pessoa.Id, alvoPessoa, AccaoAuditoria.Criado, null, null, $"{pessoa.Nome}, {pessoa.Perfil}");
                    else if (e.State == EntityState.Modified)
                    {
                        Alteracoes(e, "Utilizador", pessoa.Id.ToString(), alvoPessoa, null,
                            nameof(pessoa.Nome), nameof(pessoa.Perfil), nameof(pessoa.Activo), nameof(pessoa.PhoneNumber), nameof(pessoa.Email));
                        if (Mudou(e, nameof(pessoa.PasswordHash)) && Original<string?>(e, nameof(pessoa.PasswordHash)) is not null)
                            Novo("Utilizador", pessoa.Id, alvoPessoa, AccaoAuditoria.Alterado, "Palavra-passe", "(anterior)", "(nova definida)");
                    }
                    break;

                case UtilizadorUnidade acesso when e.State is EntityState.Added or EntityState.Deleted:
                    Novo("Acesso a unidade", $"{acesso.UtilizadorId}/{acesso.UnidadeId}",
                        $"Utilizador {EmailUtilizador(db, acesso.UtilizadorId)}",
                        e.State == EntityState.Added ? AccaoAuditoria.Criado : AccaoAuditoria.Removido, "Unidade",
                        e.State == EntityState.Deleted ? NomeUnidade(db, acesso.UnidadeId) : null,
                        e.State == EntityState.Added ? NomeUnidade(db, acesso.UnidadeId) : null);
                    break;

                case Lote lote when e.State == EntityState.Added:
                    Novo("Entrada de grão", lote.Id, $"Silo {CodigoSilo(db, lote.SiloId)}", AccaoAuditoria.Criado, "Lote", null,
                        $"{Valor((double)lote.ToneladasEntrada)} t, {Valor(lote.HumidadeEntrada)}% humidade, {Formato.Kwanzas(lote.PrecoToneladaKz)}/t" +
                        (lote.Origem is null ? "" : $", {lote.Origem}"), lote.SiloId);
                    break;
            }
        }

        // Mapeamentos: um resumo por conector (um CSV pode mexer em centenas de sensores de uma vez).
        foreach (var grupo in entradas.Where(e => e.Entity is MapeamentoTag).GroupBy(e => ((MapeamentoTag)e.Entity).ConectorId))
        {
            var novos = grupo.Count(e => e.State == EntityState.Added);
            var alterados = grupo.Count(e => e.State == EntityState.Modified);
            var removidos = grupo.Count(e => e.State == EntityState.Deleted);
            Novo("Mapeamentos", grupo.Key, $"Conector {NomeConector(db, grupo.Key)}", AccaoAuditoria.Alterado, "Mapeamentos", null,
                $"{novos} novo(s), {alterados} alterado(s), {removidos} removido(s)");
        }

        // Saídas de grão: uma linha por silo e destino.
        var saidas = entradas.Where(e => e.State == EntityState.Added && e.Entity is MovimentoLote).Select(e => (MovimentoLote)e.Entity).ToList();
        foreach (var grupo in saidas.GroupBy(m => (Silo: SiloDoLote(db, m.LoteId), m.Destino)))
            Novo("Saída de grão", grupo.Key.Silo?.ToString() ?? "", $"Silo {(grupo.Key.Silo is { } sid ? CodigoSilo(db, sid) : "?")}",
                AccaoAuditoria.Criado, "Saída", null, $"{Valor((double)grupo.Sum(m => m.Toneladas))} t para {grupo.Key.Destino}", grupo.Key.Silo);

        if (registos.Count > 0)
            db.RegistosAuditoria.AddRange(registos);

        // ---------- ajudas ----------

        void Generico(EntityEntry e, string entidade, Guid id, string alvo, Guid? silo, params string[] campos)
        {
            if (e.State == EntityState.Added) Novo(entidade, id, alvo, AccaoAuditoria.Criado, null, null, alvo);
            else if (e.State == EntityState.Deleted) Novo(entidade, id, alvo, AccaoAuditoria.Removido, null, alvo, null);
            else Alteracoes(e, entidade, id.ToString(), alvo, silo, campos);
        }

        void Alteracoes(EntityEntry e, string entidade, string id, string alvo, Guid? silo, params string[] campos)
        {
            foreach (var campo in campos.Where(c => Mudou(e, c)))
                Novo(entidade, id, alvo, AccaoAuditoria.Alterado, campo,
                    Texto(e.Property(campo).OriginalValue, campo), Texto(e.Property(campo).CurrentValue, campo), silo);
        }
    }

    // O UserManager do Identity marca todas as propriedades como alteradas: só conta o que mudou mesmo.
    private static bool Mudou(EntityEntry e, string campo) =>
        e.State == EntityState.Modified && e.Property(campo).IsModified && !Equals(e.Property(campo).OriginalValue, e.Property(campo).CurrentValue);

    private static T? Original<T>(EntityEntry e, string campo) => (T?)e.Property(campo).OriginalValue;

    private static string Valor(double v) => v.ToString("0.###", CultureInfo.InvariantCulture).Replace('.', ',');

    private static string? Texto(object? valor, string campo) => valor switch
    {
        null => null,
        double d => Valor(d),
        bool b => b ? "sim" : "não",
        string s when campo.Contains("Json") => Ocultar(s),
        _ => Convert.ToString(valor, CultureInfo.InvariantCulture)
    };

    /// <summary>Palavras-passe dentro do JSON de um conector (ex.: OPC UA) nunca vão para a auditoria.</summary>
    private static string Ocultar(string json) => PalavraPasseNoJson().Replace(json, "\"$1\":\"***\"");

    [GeneratedRegex("\"(palavraPasse|password|senha)\"\\s*:\\s*\"[^\"]*\"", RegexOptions.IgnoreCase)]
    private static partial Regex PalavraPasseNoJson();

    private static string CodigoSilo(SiloWatchDbContext db, Guid id) =>
        db.Silos.Local.FirstOrDefault(s => s.Id == id)?.Codigo
        ?? db.Silos.AsNoTracking().Where(s => s.Id == id).Select(s => s.Codigo).FirstOrDefault() ?? "?";

    private static string NomeUnidade(SiloWatchDbContext db, Guid id) =>
        db.Unidades.Local.FirstOrDefault(u => u.Id == id)?.Nome
        ?? db.Unidades.AsNoTracking().Where(u => u.Id == id).Select(u => u.Nome).FirstOrDefault() ?? "?";

    private static string NomeConector(SiloWatchDbContext db, Guid id) =>
        db.Conectores.Local.FirstOrDefault(c => c.Id == id)?.Nome
        ?? db.Conectores.AsNoTracking().Where(c => c.Id == id).Select(c => c.Nome).FirstOrDefault() ?? "?";

    private static string EmailUtilizador(SiloWatchDbContext db, Guid id) =>
        db.Users.Local.FirstOrDefault(u => u.Id == id)?.Email
        ?? db.Users.AsNoTracking().Where(u => u.Id == id).Select(u => u.Email).FirstOrDefault() ?? "?";

    private static Guid? SiloDoLote(SiloWatchDbContext db, Guid loteId) =>
        db.Lotes.Local.FirstOrDefault(l => l.Id == loteId)?.SiloId
        ?? db.Lotes.AsNoTracking().Where(l => l.Id == loteId).Select(l => (Guid?)l.SiloId).FirstOrDefault();
}
