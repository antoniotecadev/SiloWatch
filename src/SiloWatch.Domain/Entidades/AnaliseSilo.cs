using SiloWatch.Domain.Analise;

namespace SiloWatch.Domain.Entidades;

/// <summary>
/// O último resultado do motor para um silo (o "instantâneo" que alimenta o painel). Há uma linha por silo,
/// actualizada a cada análise. O detalhe de cada sensor vai em JSON (SensoresJson), porque só se lê inteiro.
/// </summary>
public class AnaliseSilo
{
    private AnaliseSilo() { }

    public AnaliseSilo(Guid siloId)
    {
        SiloId = siloId;
    }

    public Guid SiloId { get; private set; }
    public DateTimeOffset CalculadoEm { get; private set; }
    public DateTimeOffset? DadosAte { get; private set; }
    public bool SemComunicacao { get; private set; }
    public int IndiceRisco { get; private set; }
    public EstadoSilo Estado { get; private set; }
    public int SensoresValidos { get; private set; }
    public int SensoresAtencao { get; private set; }
    public int SensoresCriticos { get; private set; }
    public int SensoresAvariados { get; private set; }
    public int SensoresSemDados { get; private set; }
    public double? DiasAteCritico { get; private set; }
    public string SensoresJson { get; private set; } = "[]";

    public void Actualizar(ResultadoAnaliseSilo r, string sensoresJson)
    {
        CalculadoEm = r.CalculadoEm;
        DadosAte = r.DadosAte;
        SemComunicacao = r.SemComunicacao;
        IndiceRisco = r.IndiceRisco;
        Estado = r.Estado;
        SensoresValidos = r.SensoresValidos;
        SensoresAtencao = r.SensoresAtencao;
        SensoresCriticos = r.SensoresCriticos;
        SensoresAvariados = r.SensoresAvariados;
        SensoresSemDados = r.SensoresSemDados;
        DiasAteCritico = r.DiasAteCritico;
        SensoresJson = sensoresJson;
    }
}
