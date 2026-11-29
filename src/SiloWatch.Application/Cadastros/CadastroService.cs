using Microsoft.EntityFrameworkCore;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Application.Acesso;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Cadastros;

/// <summary>
/// Casos de uso dos cadastros (RF-01 a RF-05). Os métodos devolvem null quando o recurso
/// pai não existe (a API responde 404) e lançam DomainException quando uma regra falha (400).
/// </summary>
public sealed class CadastroService(IAppDbContext db, ControloAcesso acesso)
{
    // ---------- Clientes (RF-01) ----------

    public async Task<ClienteResposta> CriarClienteAsync(CriarClientePedido pedido, CancellationToken ct)
    {
        var cliente = new Cliente(pedido.Nome, pedido.Nif, pedido.Contacto);
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync(ct);
        return new ClienteResposta(cliente.Id, cliente.Nome, cliente.Nif, cliente.Contacto, 0);
    }

    /// <summary>Só os clientes com pelo menos uma unidade visível para o utilizador (RF-35).</summary>
    public async Task<IReadOnlyList<ClienteResposta>> ListarClientesAsync(CancellationToken ct)
    {
        var consulta = db.Clientes.AsNoTracking();
        if (await acesso.UnidadesPermitidasAsync(ct) is { } permitidas)
        {
            var lista = permitidas.ToList();
            consulta = consulta.Where(c => c.Unidades.Any(u => lista.Contains(u.Id)));
        }

        return await consulta
            .OrderBy(c => c.Nome)
            .Select(c => new ClienteResposta(c.Id, c.Nome, c.Nif, c.Contacto, c.Unidades.Count))
            .ToListAsync(ct);
    }

    // ---------- Unidades (RF-01) ----------

    public async Task<UnidadeResposta?> CriarUnidadeAsync(Guid clienteId, CriarUnidadePedido pedido, CancellationToken ct)
    {
        if (!await db.Clientes.AnyAsync(c => c.Id == clienteId, ct))
            return null;

        var unidade = new Unidade(clienteId, pedido.Nome, pedido.Localidade, pedido.Latitude, pedido.Longitude);
        db.Unidades.Add(unidade);
        await db.SaveChangesAsync(ct);
        return new UnidadeResposta(unidade.Id, clienteId, unidade.Nome, unidade.Localidade,
            unidade.Latitude, unidade.Longitude, 0);
    }

    public async Task<IReadOnlyList<UnidadeResposta>?> ListarUnidadesAsync(Guid clienteId, CancellationToken ct)
    {
        if (!await db.Clientes.AnyAsync(c => c.Id == clienteId, ct))
            return null;

        var consulta = db.Unidades.AsNoTracking().Where(u => u.ClienteId == clienteId);
        if (await acesso.UnidadesPermitidasAsync(ct) is { } permitidas)
        {
            var lista = permitidas.ToList();
            consulta = consulta.Where(u => lista.Contains(u.Id));
        }

        return await consulta
            .OrderBy(u => u.Nome)
            .Select(u => new UnidadeResposta(u.Id, u.ClienteId, u.Nome, u.Localidade, u.Latitude, u.Longitude, u.Silos.Count))
            .ToListAsync(ct);
    }

    // ---------- Tipos de grão (RF-04) ----------

    public async Task<TipoGraoResposta> CriarTipoGraoAsync(CriarTipoGraoPedido pedido, CancellationToken ct)
    {
        var nome = pedido.Nome?.Trim() ?? string.Empty;
        if (await db.TiposGrao.AnyAsync(t => t.Nome == nome, ct))
            throw new DomainException($"Já existe um tipo de grão chamado '{nome}'.");

        var tipo = new TipoGrao(nome, pedido.Parametros);
        db.TiposGrao.Add(tipo);
        await db.SaveChangesAsync(ct);
        return new TipoGraoResposta(tipo.Id, tipo.Nome, tipo.Parametros);
    }

    public async Task<IReadOnlyList<TipoGraoResposta>> ListarTiposGraoAsync(CancellationToken ct)
    {
        var tipos = await db.TiposGrao.AsNoTracking().OrderBy(t => t.Nome).ToListAsync(ct);
        return tipos.Select(t => new TipoGraoResposta(t.Id, t.Nome, t.Parametros)).ToList();
    }

    // ---------- Silos (RF-02, RF-03) ----------

    public async Task<SiloDetalhe?> CriarSiloAsync(Guid unidadeId, CriarSiloPedido pedido, CancellationToken ct)
    {
        if (!await db.Unidades.AnyAsync(u => u.Id == unidadeId, ct))
            return null;
        if (!await db.TiposGrao.AnyAsync(t => t.Id == pedido.TipoGraoId, ct))
            throw new DomainException("O tipo de grão indicado não existe.");
        if (await db.Silos.AnyAsync(s => s.UnidadeId == unidadeId && s.Codigo == pedido.Codigo, ct))
            throw new DomainException($"Já existe um silo com o código '{pedido.Codigo}' nesta unidade.");

        var silo = new Silo(unidadeId, pedido.Codigo, pedido.CapacidadeToneladas, pedido.Tipo,
            pedido.AlturaMetros, pedido.PotenciaVentiladoresKw, pedido.TipoGraoId);
        silo.GerarCabosESensores(pedido.NumeroCabos, pedido.SensoresPorCabo);

        db.Silos.Add(silo); // adiciona também os cabos e os sensores
        await db.SaveChangesAsync(ct);
        return await ObterSiloAsync(silo.Id, ct);
    }

    public async Task<IReadOnlyList<SiloResumo>?> ListarSilosAsync(Guid unidadeId, CancellationToken ct)
    {
        if (!await db.Unidades.AnyAsync(u => u.Id == unidadeId, ct))
            return null;

        return await db.Silos.AsNoTracking()
            .Where(s => s.UnidadeId == unidadeId)
            .OrderBy(s => s.Codigo)
            .Select(s => new SiloResumo(s.Id, s.UnidadeId, s.Codigo, s.CapacidadeToneladas, s.Tipo,
                s.TipoGrao!.Nome, s.Cabos.Count, s.Cabos.SelectMany(c => c.Sensores).Count()))
            .ToListAsync(ct);
    }

    public async Task<SiloDetalhe?> ObterSiloAsync(Guid siloId, CancellationToken ct)
    {
        var silo = await db.Silos.AsNoTracking()
            .Include(s => s.TipoGrao)
            .Include(s => s.Cabos).ThenInclude(c => c.Sensores)
            .FirstOrDefaultAsync(s => s.Id == siloId, ct);

        if (silo is null)
            return null;

        var cabos = silo.Cabos
            .OrderBy(c => c.Numero)
            .Select(c => new CaboResposta(c.Numero, c.PosicaoX, c.PosicaoY,
                c.Sensores.OrderBy(s => s.Nivel)
                    .Select(s => new SensorResposta(s.Id, s.Nivel, s.AlturaMetros, s.Endereco, s.Estado))
                    .ToList()))
            .ToList();

        return new SiloDetalhe(silo.Id, silo.UnidadeId, silo.Codigo, silo.CapacidadeToneladas, silo.Tipo,
            silo.AlturaMetros, silo.PotenciaVentiladoresKw, silo.TipoGrao?.Nome ?? string.Empty, cabos);
    }

    // ---------- Parâmetros por silo (RF-05) ----------

    public async Task<ParametrosSiloResposta?> ObterParametrosSiloAsync(Guid siloId, CancellationToken ct)
    {
        var silo = await CarregarSiloComParametrosAsync(siloId, ct);
        return silo is null ? null : Resposta(silo);
    }

    public async Task<ParametrosSiloResposta?> DefinirParametroSiloAsync(Guid siloId, string chave, double valor, CancellationToken ct)
    {
        var silo = await CarregarSiloComParametrosAsync(siloId, ct);
        if (silo is null)
            return null;

        silo.DefinirParametro(chave, valor, silo.TipoGrao!.Parametros);
        await db.SaveChangesAsync(ct);
        return Resposta(silo);
    }

    public async Task<ParametrosSiloResposta?> RemoverParametroSiloAsync(Guid siloId, string chave, CancellationToken ct)
    {
        var silo = await CarregarSiloComParametrosAsync(siloId, ct);
        if (silo is null)
            return null;

        silo.RemoverParametro(chave);
        await db.SaveChangesAsync(ct);
        return Resposta(silo);
    }

    private Task<Silo?> CarregarSiloComParametrosAsync(Guid siloId, CancellationToken ct) =>
        db.Silos
            .Include(s => s.TipoGrao)
            .Include(s => s.Parametros)
            .FirstOrDefaultAsync(s => s.Id == siloId, ct);

    private static ParametrosSiloResposta Resposta(Silo silo) =>
        new(silo.ParametrosEfectivos(silo.TipoGrao!.Parametros),
            silo.Parametros.ToDictionary(p => p.Chave, p => p.Valor));
}
