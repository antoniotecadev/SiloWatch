using System.Text.Json;
using System.Text.Json.Serialization;

namespace SiloWatch.Connectors.Simulador;

/// <summary>
/// Converte o JSON de configuração de um conector "Simulador" (guardado na API) em ConfiguracaoSimulador.
/// Exemplo (todos os campos são opcionais):
/// <code>
/// {
///   "semente": 42, "temperaturaBase": 24, "amplitudeDiaria": 1.5, "ruido": 0.15,
///   "cenarios": [
///     { "tipo": "PontoQuente", "endereco": "S3.C2.N4", "inicio": "2026-11-23T08:00:00Z", "velocidadeGrausDia": 0.8 },
///     { "tipo": "SensorAvariado", "endereco": "S1.C1.N1", "inicio": "2026-11-23T08:00:00Z", "avaria": "SemSinal" },
///     { "tipo": "MigracaoHumidade", "inicio": "2026-11-23T08:00:00Z", "velocidadeGrausDia": 0.2, "silo": "S2" }
///   ]
/// }
/// </code>
/// </summary>
public static class ConfiguracaoSimuladorJson
{
    private static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static ConfiguracaoSimulador Ler(JsonElement json, IReadOnlyList<SensorSimulado> sensores)
    {
        var dto = json.ValueKind == JsonValueKind.Object
            ? json.Deserialize<Dto>(Opcoes) ?? new Dto()
            : new Dto();
        var omissao = new ConfiguracaoSimulador { Sensores = sensores };

        return new ConfiguracaoSimulador
        {
            Sensores = sensores,
            Semente = dto.Semente ?? omissao.Semente,
            TemperaturaBase = dto.TemperaturaBase ?? omissao.TemperaturaBase,
            AmplitudeDiaria = dto.AmplitudeDiaria ?? omissao.AmplitudeDiaria,
            Ruido = dto.Ruido ?? omissao.Ruido,
            Cenarios = (dto.Cenarios ?? []).Select(Converter).ToList()
        };
    }

    private static Cenario Converter(CenarioDto c) => c.Tipo?.ToLowerInvariant() switch
    {
        "pontoquente" => new CenarioPontoQuente(
            Obrigatorio(c.Endereco, "endereco"), c.Inicio, c.VelocidadeGrausDia ?? 0.8, c.FactorVizinhos ?? 0.5),
        "sensoravariado" => new CenarioSensorAvariado(
            Obrigatorio(c.Endereco, "endereco"), c.Inicio, c.Avaria ?? TipoAvaria.SemSinal),
        "migracaohumidade" => new CenarioMigracaoHumidade(c.Inicio, c.VelocidadeGrausDia ?? 0.2, c.Silo),
        _ => throw new FormatException(
            $"Cenário desconhecido: '{c.Tipo}'. Use PontoQuente, SensorAvariado ou MigracaoHumidade.")
    };

    private static string Obrigatorio(string? valor, string campo) =>
        string.IsNullOrWhiteSpace(valor) ? throw new FormatException($"O cenário precisa do campo '{campo}'.") : valor;

    private sealed class Dto
    {
        public int? Semente { get; set; }
        public double? TemperaturaBase { get; set; }
        public double? AmplitudeDiaria { get; set; }
        public double? Ruido { get; set; }
        public List<CenarioDto>? Cenarios { get; set; }
    }

    private sealed class CenarioDto
    {
        public string? Tipo { get; set; }
        public string? Endereco { get; set; }
        public string? Silo { get; set; }
        public DateTimeOffset Inicio { get; set; }
        public double? VelocidadeGrausDia { get; set; }
        public double? FactorVizinhos { get; set; }
        public TipoAvaria? Avaria { get; set; }
    }
}
