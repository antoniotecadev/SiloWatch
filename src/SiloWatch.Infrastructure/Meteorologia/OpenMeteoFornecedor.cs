using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using SiloWatch.Application.Meteorologia;
using SiloWatch.Domain.Decisao;

namespace SiloWatch.Infrastructure.Meteorologia;

/// <summary>
/// Meteorologia real (RF-23) do Open-Meteo (https://open-meteo.com): gratuito, sem chave, com previsão hora a
/// hora. Pede 3 dias a partir da meia-noite de hoje (UTC), o que cobre as horas passadas de hoje e as
/// próximas 48 h. O HttpClient (com timeout curto) é configurado no Program.cs da API.
/// </summary>
public sealed class OpenMeteoFornecedor(HttpClient http) : IFornecedorMeteorologia
{
    public const string NomeFonte = "Open-Meteo";
    public string Nome => NomeFonte;

    public async Task<IReadOnlyList<HoraPrevisao>> ObterAsync(double latitude, double longitude, CancellationToken ct)
    {
        // Invariant: as coordenadas vão com ponto decimal (-12.5763), seja qual for a cultura do servidor.
        var url = FormattableString.Invariant($"v1/forecast?latitude={latitude}&longitude={longitude}") +
                  "&hourly=temperature_2m,relative_humidity_2m,precipitation,precipitation_probability" +
                  "&forecast_days=3&timezone=UTC";

        var resposta = await http.GetFromJsonAsync<Resposta>(url, ct)
            ?? throw new InvalidOperationException("Resposta vazia do Open-Meteo.");
        var h = resposta.Hourly ?? throw new InvalidOperationException("O Open-Meteo não devolveu a previsão horária.");

        var horas = new List<HoraPrevisao>(h.Time.Count);
        for (var i = 0; i < h.Time.Count; i++)
        {
            if (h.Temperature[i] is not { } t || h.Humidity[i] is not { } hr)
                continue;
            var hora = DateTimeOffset.ParseExact(h.Time[i], "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
            horas.Add(new HoraPrevisao(hora, t, hr, h.Precipitation?[i] ?? 0, h.PrecipitationProbability?[i]));
        }
        return horas;
    }

    private sealed class Resposta
    {
        [JsonPropertyName("hourly")] public Horario? Hourly { get; set; }
    }

    private sealed class Horario
    {
        [JsonPropertyName("time")] public List<string> Time { get; set; } = [];
        [JsonPropertyName("temperature_2m")] public List<double?> Temperature { get; set; } = [];
        [JsonPropertyName("relative_humidity_2m")] public List<double?> Humidity { get; set; } = [];
        [JsonPropertyName("precipitation")] public List<double?>? Precipitation { get; set; }
        [JsonPropertyName("precipitation_probability")] public List<int?>? PrecipitationProbability { get; set; }
    }
}
