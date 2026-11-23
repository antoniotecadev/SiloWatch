namespace SiloWatch.Domain.Tests;

/// <summary>Relógio controlado pelo teste: permite "viajar no tempo" sem esperar.</summary>
public sealed class RelogioFixo(DateTimeOffset inicio) : TimeProvider
{
    private DateTimeOffset _agora = inicio;

    public override DateTimeOffset GetUtcNow() => _agora;

    public void Avancar(TimeSpan tempo) => _agora += tempo;
}
