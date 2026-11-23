namespace SiloWatch.Domain.Entidades;

/// <summary>
/// Diz onde se lê cada sensor: "o sensor S1.C2.N4 está no nó ns=2;s=Silo1.C2.N4 do servidor OPC UA".
/// Cada sensor tem no máximo um mapeamento (a chave primária é o SensorId).
/// </summary>
public class MapeamentoTag
{
    private MapeamentoTag() { }

    internal MapeamentoTag(Guid sensorId, Guid conectorId, string endereco)
    {
        SensorId = sensorId;
        ConectorId = conectorId;
        Endereco = endereco;
    }

    public Guid SensorId { get; private set; }
    public Guid ConectorId { get; private set; }
    public string Endereco { get; private set; } = string.Empty;

    internal void AlterarEndereco(string endereco) => Endereco = endereco;
}
