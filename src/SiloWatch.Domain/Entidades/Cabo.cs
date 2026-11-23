namespace SiloWatch.Domain.Entidades;

/// <summary>Cabo de termometria pendurado no silo, com vários sensores ao longo do comprimento.</summary>
public class Cabo
{
    private Cabo() { }

    internal Cabo(Guid siloId, int numero, double posicaoX, double posicaoY)
    {
        Id = Guid.NewGuid();
        SiloId = siloId;
        Numero = numero;
        PosicaoX = posicaoX;
        PosicaoY = posicaoY;
    }

    public Guid Id { get; private set; }
    public Guid SiloId { get; private set; }
    public int Numero { get; private set; }
    public double PosicaoX { get; private set; }
    public double PosicaoY { get; private set; }
    public List<Sensor> Sensores { get; private set; } = [];

    internal void AdicionarSensor(int nivel, double alturaMetros, string endereco) =>
        Sensores.Add(new Sensor(Id, nivel, alturaMetros, endereco));
}
