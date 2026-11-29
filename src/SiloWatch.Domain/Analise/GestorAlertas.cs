using SiloWatch.Domain.Entidades;

namespace SiloWatch.Domain.Analise;

/// <summary>
/// Junta o resultado do motor com os alertas que já estão abertos (RN-09 e RN-10):
///  - ocorrência sem alerta aberto (mesmo sensor + mesma regra) → alerta novo;
///  - ocorrência com alerta aberto → actualiza esse alerta (nunca duplica);
///  - alerta aberto cuja regra deixou de disparar → conta o tempo em condição normal (resolve ao fim de 24 h).
/// Os alertas de um sensor que agora está avariado ou sem dados ficam como estão: não se sabe se o
/// problema passou, por isso não se conta tempo normal.
/// </summary>
public static class GestorAlertas
{
    /// <summary>Devolve os alertas novos. Os abertos recebidos são alterados no próprio objecto.</summary>
    public static IReadOnlyList<Alerta> Reconciliar(ResultadoAnaliseSilo resultado, IReadOnlyList<Alerta> abertos, DateTimeOffset agora)
    {
        var porChave = abertos
            .Where(a => a.Aberto)
            .GroupBy(a => (a.SensorId, a.Regra))
            .ToDictionary(g => g.Key, g => g.OrderBy(a => a.CriadoEm).First());

        var novos = new List<Alerta>();
        var activos = new HashSet<(Guid, RegraAnalise)>();

        foreach (var sensor in resultado.Sensores)
        {
            foreach (var ocorrencia in sensor.Ocorrencias)
            {
                var chave = (sensor.SensorId, ocorrencia.Regra);
                activos.Add(chave);
                if (porChave.TryGetValue(chave, out var existente))
                    existente.Actualizar(sensor, ocorrencia, agora);
                else
                    novos.Add(Alerta.Abrir(resultado.SiloId, sensor, ocorrencia, agora));
            }
        }

        var estadoPorSensor = resultado.Sensores.ToDictionary(s => s.SensorId, s => s.Estado);
        foreach (var (chave, alerta) in porChave)
        {
            if (activos.Contains(chave))
                continue;
            if (!estadoPorSensor.TryGetValue(alerta.SensorId, out var estado))
                continue; // sensor já não pertence ao silo

            var podeAvaliar = alerta.Regra == RegraAnalise.SensorAvariado
                ? estado != EstadoSensor.SemDados              // voltou a dar valores de confiança
                : estado is EstadoSensor.Normal or EstadoSensor.Atencao or EstadoSensor.Critico;
            if (podeAvaliar)
                alerta.RegistarCondicaoNormal(agora);
        }

        return novos;
    }
}
