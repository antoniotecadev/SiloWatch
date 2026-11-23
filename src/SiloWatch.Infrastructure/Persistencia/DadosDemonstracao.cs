using Microsoft.EntityFrameworkCore;
using SiloWatch.Domain.Entidades;
using SiloWatch.Domain.Parametros;

namespace SiloWatch.Infrastructure.Persistencia;

/// <summary>
/// Cliente fictício do guião da demonstração: uma moagem de milho em Benguela com 4 silos
/// e uma unidade no Lobito com 2 silos de trigo. Todos os valores são ilustrativos.
/// Só corre se a base de dados estiver vazia.
/// </summary>
public static class DadosDemonstracao
{
    public static async Task CarregarAsync(SiloWatchDbContext db, CancellationToken ct = default)
    {
        if (await db.Clientes.AnyAsync(ct))
            return;

        var milho = new TipoGrao("Milho");
        var trigo = new TipoGrao("Trigo");
        var feijao = new TipoGrao("Feijão", new ParametrosAnalise { TemperaturaAtencao = 26, TemperaturaCritica = 30 });
        db.TiposGrao.AddRange(milho, trigo, feijao);

        var cliente = new Cliente("Moagem Exemplo, Lda.", nif: null, contacto: "geral@moagem-exemplo.ao");
        var benguela = new Unidade(cliente.Id, "Moagem de Benguela", "Benguela", -12.5763, 13.4055);
        var lobito = new Unidade(cliente.Id, "Armazém do Lobito", "Lobito", -12.3644, 13.5361);
        db.Clientes.Add(cliente);
        db.Unidades.AddRange(benguela, lobito);

        for (var i = 1; i <= 4; i++)
        {
            var silo = new Silo(benguela.Id, $"S{i}", 1000m, TipoSilo.Metalico,
                alturaMetros: 18, potenciaVentiladoresKw: 15, milho.Id);
            silo.GerarCabosESensores(numeroCabos: 6, sensoresPorCabo: 8);
            db.Silos.Add(silo);
        }

        for (var i = 1; i <= 2; i++)
        {
            var silo = new Silo(lobito.Id, $"L{i}", 1500m, TipoSilo.Betao,
                alturaMetros: 22, potenciaVentiladoresKw: 22, trigo.Id);
            silo.GerarCabosESensores(numeroCabos: 8, sensoresPorCabo: 10);
            db.Silos.Add(silo);
        }

        await db.SaveChangesAsync(ct);
    }
}
