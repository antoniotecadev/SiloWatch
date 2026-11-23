using SiloWatch.Domain.Comum;

namespace SiloWatch.Domain.Entidades;

/// <summary>Uma fábrica ou armazém de um cliente (ex.: Moagem de Benguela).</summary>
public class Unidade
{
    private Unidade() { }

    public Unidade(Guid clienteId, string nome, string? localidade, double latitude, double longitude,
        string fusoHorario = "Africa/Luanda")
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("O nome da unidade é obrigatório.");
        if (latitude is < -90 or > 90)
            throw new DomainException("A latitude tem de estar entre -90 e 90.");
        if (longitude is < -180 or > 180)
            throw new DomainException("A longitude tem de estar entre -180 e 180.");

        Id = Guid.NewGuid();
        ClienteId = clienteId;
        Nome = nome.Trim();
        Localidade = localidade?.Trim() ?? string.Empty;
        Latitude = latitude;
        Longitude = longitude;
        FusoHorario = fusoHorario;
    }

    public Guid Id { get; private set; }
    public Guid ClienteId { get; private set; }
    public Cliente? Cliente { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public string Localidade { get; private set; } = string.Empty;

    /// <summary>As coordenadas servem para pedir a meteorologia (semana 5).</summary>
    public double Latitude { get; private set; }
    public double Longitude { get; private set; }
    public string FusoHorario { get; private set; } = "Africa/Luanda";
    public List<Silo> Silos { get; private set; } = [];
}
