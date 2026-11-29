using SiloWatch.Domain.Decisao;

namespace SiloWatch.Application.Meteorologia;

/// <summary>
/// Um serviço de meteorologia (RF-23): temperatura, humidade e chuva, hora a hora, para as próximas 48 h.
/// A implementação real (Open-Meteo) está na Infrastructure; a de demonstração está aqui.
/// </summary>
public interface IFornecedorMeteorologia
{
    string Nome { get; }
    Task<IReadOnlyList<HoraPrevisao>> ObterAsync(double latitude, double longitude, CancellationToken ct);
}

public enum FonteMeteorologia { Real, Demonstracao }

/// <summary>
/// Que fonte usar: a real (por omissão) ou a de demonstração. Pode mudar-se a quente (endpoint de
/// demonstração), por isso é um singleton em memória; ao reiniciar volta ao valor da configuração.
/// </summary>
public sealed class PreferenciaMeteorologia(FonteMeteorologia inicial)
{
    public FonteMeteorologia Fonte { get; set; } = inicial;
}

/// <summary>
/// Previsão de demonstração: um dia típico de cacimbo, com noites frescas e secas e uma tarde de chuva
/// no segundo dia. É determinística (o mesmo dia dá sempre os mesmos valores) e não precisa de internet.
/// Serve para o guião da demonstração (secção 10: "arejar esta noite das 02h00 às 06h00") e como reserva
/// quando o serviço real não responde.
/// </summary>
public sealed class PrevisaoDemonstracao(TimeProvider relogio) : IFornecedorMeteorologia
{
    public const string NomeFonte = "Demonstração";
    public string Nome => NomeFonte;

    public Task<IReadOnlyList<HoraPrevisao>> ObterAsync(double latitude, double longitude, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var inicio = new DateTimeOffset(agora.UtcTicks - agora.UtcTicks % TimeSpan.TicksPerHour, TimeSpan.Zero).AddHours(-24);
        var horas = Enumerable.Range(0, 24 + 72).Select(i => Hora(inicio.AddHours(i), inicio)).ToList();
        return Task.FromResult<IReadOnlyList<HoraPrevisao>>(horas);
    }

    private static HoraPrevisao Hora(DateTimeOffset hora, DateTimeOffset inicio)
    {
        var local = hora.ToOffset(TimeSpan.FromHours(1)).TimeOfDay.TotalHours;   // hora de Luanda
        // Temperatura: mínima de 16,5 °C às 04h, máxima de 27,5 °C às 15h.
        var temperatura = 22 + 5.5 * Math.Cos(2 * Math.PI * (local - 15) / 24);
        // Humidade: mais seca de madrugada (ar continental) e mais húmida ao fim da tarde (brisa do mar).
        var humidade = 68 + 12 * Math.Sin(2 * Math.PI * (local - 13) / 24);
        // Chuva: no segundo dia, entre as 14h e as 18h.
        var dia = (hora.ToOffset(TimeSpan.FromHours(1)).Date - inicio.ToOffset(TimeSpan.FromHours(1)).Date).Days;
        var chuva = dia == 2 && local is >= 14 and < 18;
        return new HoraPrevisao(hora, Math.Round(temperatura, 1), Math.Round(humidade, 0), chuva ? 1.5 : 0, chuva ? 80 : 5);
    }
}
