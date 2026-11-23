using System.Text.Json;
using SiloWatch.Domain.Comum;

namespace SiloWatch.Domain.Entidades;

/// <summary>
/// Uma fonte de dados dentro de um gateway: o simulador, um servidor OPC UA, um PLC S7...
/// A configuração específica de cada tipo (URL, semente do simulador...) fica num JSON,
/// para não precisarmos de uma tabela por tipo de conector.
/// </summary>
public class Conector
{
    private Conector() { }

    internal Conector(Guid gatewayId, string nome, TipoConector tipo, string? configuracaoJson)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("O nome do conector é obrigatório.");
        if (nome.Trim().Length > 100)
            throw new DomainException("O nome do conector não pode ter mais de 100 caracteres.");

        Id = Guid.NewGuid();
        GatewayId = gatewayId;
        Nome = nome.Trim();
        Tipo = tipo;
        Activo = false; // só começa a ler depois de o técnico testar e activar (HU-09)
        ActualizarConfiguracao(configuracaoJson);
    }

    public Guid Id { get; private set; }
    public Guid GatewayId { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public TipoConector Tipo { get; private set; }
    public string ConfiguracaoJson { get; private set; } = "{}";
    public bool Activo { get; private set; }
    public List<MapeamentoTag> Mapeamentos { get; private set; } = [];

    public void Activar() => Activo = true;

    public void Desactivar() => Activo = false;

    public void ActualizarConfiguracao(string? configuracaoJson)
    {
        var json = string.IsNullOrWhiteSpace(configuracaoJson) ? "{}" : configuracaoJson;
        bool eObjecto;
        try
        {
            using var documento = JsonDocument.Parse(json);
            eObjecto = documento.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            throw new DomainException("A configuração do conector não é JSON válido.");
        }

        if (!eObjecto)
            throw new DomainException("A configuração do conector tem de ser um objecto JSON, por exemplo { \"url\": \"...\" }.");

        ConfiguracaoJson = json;
    }

    /// <summary>
    /// Liga um sensor a um endereço desta fonte (ex.: ns=2;s=Silo1.C2.N4 ou DB1.DBD0).
    /// Se o sensor já estava mapeado neste conector, só muda o endereço.
    /// </summary>
    public void Mapear(Guid sensorId, string endereco)
    {
        endereco = endereco?.Trim() ?? string.Empty;
        if (endereco.Length is 0 or > 200)
            throw new DomainException("O endereço do sensor é obrigatório e não pode ter mais de 200 caracteres.");
        if (Mapeamentos.Any(m => m.SensorId != sensorId && m.Endereco == endereco))
            throw new DomainException($"O endereço '{endereco}' já está atribuído a outro sensor neste conector.");

        var existente = Mapeamentos.FirstOrDefault(m => m.SensorId == sensorId);
        if (existente is null)
            Mapeamentos.Add(new MapeamentoTag(sensorId, Id, endereco));
        else
            existente.AlterarEndereco(endereco);
    }

    public void RemoverMapeamento(Guid sensorId)
    {
        var existente = Mapeamentos.FirstOrDefault(m => m.SensorId == sensorId);
        if (existente is not null) Mapeamentos.Remove(existente);
    }
}
