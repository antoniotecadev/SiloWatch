using SiloWatch.Domain.Comum;

namespace SiloWatch.Domain.Entidades;

/// <summary>
/// RF-25: o que se decidiu sobre uma janela de arejamento recomendada. Aceite → (ligaram-se os ventiladores)
/// → Executada; ou Rejeitada, com o motivo. Fica o registo de quem e quando.
/// </summary>
public class DecisaoArejamento
{
    private DecisaoArejamento() { }

    private DecisaoArejamento(Guid siloId, DateTimeOffset inicio, DateTimeOffset fim, double energiaKWh,
        EstadoDecisaoArejamento estado, string utilizador, string? nota, DateTimeOffset agora)
    {
        if (fim <= inicio)
            throw new DomainException("O fim da janela tem de ser depois do início.");
        if (fim - inicio > TimeSpan.FromHours(48))
            throw new DomainException("Uma janela de arejamento não pode ter mais de 48 h.");
        if (energiaKWh < 0)
            throw new DomainException("A energia estimada não pode ser negativa.");
        if (string.IsNullOrWhiteSpace(utilizador))
            throw new DomainException("Indique quem registou a decisão.");
        if (nota?.Trim().Length > 500)
            throw new DomainException("A nota não pode ter mais de 500 caracteres.");

        Id = Guid.NewGuid();
        SiloId = siloId;
        Inicio = inicio;
        Fim = fim;
        EnergiaKWh = energiaKWh;
        Estado = estado;
        RegistadaPor = utilizador.Trim();
        RegistadaEm = agora;
        Nota = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim();
    }

    public static DecisaoArejamento Aceitar(Guid siloId, DateTimeOffset inicio, DateTimeOffset fim, double energiaKWh,
        string utilizador, string? nota, DateTimeOffset agora) =>
        new(siloId, inicio, fim, energiaKWh, EstadoDecisaoArejamento.Aceite, utilizador, nota, agora);

    public static DecisaoArejamento Rejeitar(Guid siloId, DateTimeOffset inicio, DateTimeOffset fim, double energiaKWh,
        string utilizador, string? nota, DateTimeOffset agora)
    {
        if (string.IsNullOrWhiteSpace(nota))
            throw new DomainException("Ao rejeitar uma recomendação, indique o motivo (ex.: ventiladores em manutenção).");
        return new(siloId, inicio, fim, energiaKWh, EstadoDecisaoArejamento.Rejeitada, utilizador, nota, agora);
    }

    public Guid Id { get; private set; }
    public Guid SiloId { get; private set; }
    public DateTimeOffset Inicio { get; private set; }
    public DateTimeOffset Fim { get; private set; }
    public double EnergiaKWh { get; private set; }
    public EstadoDecisaoArejamento Estado { get; private set; }
    public string RegistadaPor { get; private set; } = string.Empty;
    public DateTimeOffset RegistadaEm { get; private set; }
    public string? ExecutadaPor { get; private set; }
    public DateTimeOffset? ExecutadaEm { get; private set; }
    public string? Nota { get; private set; }

    public void MarcarExecutada(string utilizador, DateTimeOffset agora)
    {
        if (Estado != EstadoDecisaoArejamento.Aceite)
            throw new DomainException("Só uma recomendação aceite pode ser marcada como executada.");
        if (string.IsNullOrWhiteSpace(utilizador))
            throw new DomainException("Indique quem executou o arejamento.");
        Estado = EstadoDecisaoArejamento.Executada;
        ExecutadaPor = utilizador.Trim();
        ExecutadaEm = agora;
    }
}
