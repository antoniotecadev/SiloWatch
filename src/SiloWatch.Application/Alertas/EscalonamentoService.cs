using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SiloWatch.Application.Abstracoes;
using SiloWatch.Application.Eventos;
using SiloWatch.Application.Notificacoes;
using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;

namespace SiloWatch.Application.Alertas;

/// <summary>Secção "Escalonamento" do appsettings.json. Os tempos por omissão são os da RN-11 (2 h e 6 h).</summary>
public sealed class OpcoesEscalonamento
{
    public const string Seccao = "Escalonamento";

    public bool Activo { get; set; } = true;

    /// <summary>Minutos sem reconhecimento até avisar o Gestor (RN-11: 2 h).</summary>
    public double MinutosGestor { get; set; } = 120;

    /// <summary>Minutos sem reconhecimento até avisar o Director (RN-11: 6 h).</summary>
    public double MinutosDirector { get; set; } = 360;

    /// <summary>De quanto em quanto tempo se procuram alertas por escalar.</summary>
    public double IntervaloSegundos { get; set; } = 60;
}

/// <summary>
/// RN-11 / RF-22: procura alertas Críticos que ninguém reconheceu e escala-os um degrau
/// (Gestor às 2 h, Director às 6 h). A regra de "quando" está no domínio (Alerta.EscalonamentoDevido);
/// aqui só se carrega, avisa, marca e grava. Corre de minuto a minuto no EscalonamentoWorker.
/// </summary>
public sealed class EscalonamentoService(
    IAppDbContext db,
    NotificacaoService notificacoes,
    CanalEventos eventos,
    IOptions<OpcoesEscalonamento> opcoes,
    TimeProvider relogio,
    ILogger<EscalonamentoService> log)
{
    /// <summary>Devolve quantos alertas foram escalados nesta passagem.</summary>
    public async Task<int> VerificarAsync(CancellationToken ct)
    {
        var o = opcoes.Value;
        var paraGestor = TimeSpan.FromMinutes(o.MinutosGestor);
        var paraDirector = TimeSpan.FromMinutes(Math.Max(o.MinutosDirector, o.MinutosGestor));
        var agora = relogio.GetUtcNow();

        // Candidatos: críticos, operacionais e ainda "Novos". O domínio decide se já é altura.
        var candidatos = await (
                from a in db.Alertas
                join s in db.Silos on a.SiloId equals s.Id
                join u in db.Unidades on s.UnidadeId equals u.Id
                where a.Estado == EstadoAlerta.Novo && a.Severidade == SeveridadeAlerta.Critico &&
                      a.Categoria == CategoriaAlerta.Operacional && a.NivelEscalonamento != NivelEscalonamento.Director
                select new { Alerta = a, s.UnidadeId, Silo = s.Codigo, Unidade = u.Nome })
            .ToListAsync(ct);

        var publicar = new List<EventoSiloWatch>();
        foreach (var c in candidatos)
        {
            if (c.Alerta.EscalonamentoDevido(agora, paraGestor, paraDirector) is not { } nivel)
                continue;

            var semReconhecimento = agora - c.Alerta.CriticoDesde!.Value;
            await notificacoes.EscalarAsync(c.Alerta, nivel, new ContextoAlerta(c.UnidadeId, c.Silo, c.Unidade), semReconhecimento, ct);
            c.Alerta.Escalar(nivel, agora);

            log.LogWarning("Alerta crítico {Alerta} (silo {Silo}, {Sensor}) sem reconhecimento há {Tempo}: escalado ao {Nivel}.",
                c.Alerta.Id, c.Silo, c.Alerta.Sensor, Formato.Duracao(semReconhecimento), nivel);
            publicar.Add(new EventoSiloWatch("alerta", c.UnidadeId, c.Alerta.SiloId, c.Alerta.Id, c.Alerta.Severidade.ToString(), agora));
        }

        if (publicar.Count == 0)
            return 0;
        await db.SaveChangesAsync(ct);
        foreach (var evento in publicar)
            eventos.Publicar(evento); // depois de gravar: o ecrã vai buscar os dados já actualizados
        return publicar.Count;
    }
}
