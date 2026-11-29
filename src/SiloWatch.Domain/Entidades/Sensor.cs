namespace SiloWatch.Domain.Entidades;

public class Sensor
{
    private Sensor() { }

    internal Sensor(Guid caboId, int nivel, double alturaMetros, string endereco)
    {
        Id = Guid.NewGuid();
        CaboId = caboId;
        Nivel = nivel;
        AlturaMetros = alturaMetros;
        Endereco = endereco;
        Tipo = TipoSensor.Temperatura;
        Estado = EstadoSensor.SemDados;
    }

    public Guid Id { get; private set; }
    public Guid CaboId { get; private set; }

    /// <summary>1 = mais perto do fundo do silo.</summary>
    public int Nivel { get; private set; }
    public double AlturaMetros { get; private set; }

    /// <summary>
    /// Endereço lógico (ex.: S1.C2.N4). Na semana 2 passa a existir o MapeamentoTag,
    /// que liga este sensor ao endereço real no PLC ou no servidor OPC UA.
    /// </summary>
    public string Endereco { get; private set; } = string.Empty;
    public TipoSensor Tipo { get; private set; }
    public EstadoSensor Estado { get; private set; }
    public DateTimeOffset? UltimaLeituraEm { get; private set; }

    /// <summary>O motor de análise (semana 3) é o único que muda o estado do sensor.</summary>
    public void DefinirEstado(EstadoSensor estado) => Estado = estado;

    /// <summary>Guarda a hora da leitura mais recente. Leituras antigas reenviadas não fazem recuar a data.</summary>
    public void RegistarLeitura(DateTimeOffset dataHora)
    {
        if (UltimaLeituraEm is null || dataHora > UltimaLeituraEm)
            UltimaLeituraEm = dataHora;
    }
}
