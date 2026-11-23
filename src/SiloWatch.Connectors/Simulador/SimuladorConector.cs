namespace SiloWatch.Connectors.Simulador;

/// <summary>
/// Conector que finge ser os sensores de um ou mais silos. É determinístico: para o mesmo instante e a
/// mesma semente devolve sempre o mesmo valor, o que permite gerar históricos e testar.
/// O relógio vem de TimeProvider, por isso os testes podem "viajar no tempo".
/// </summary>
public sealed class SimuladorConector : IConectorLeitura
{
    private static readonly TimeSpan FusoLuanda = TimeSpan.FromHours(1);

    private readonly ConfiguracaoSimulador _config;
    private readonly TimeProvider _relogio;
    private readonly Dictionary<string, SensorSimulado> _sensores;

    // Por silo: nível mais alto (o "topo") e número de cabos (para fechar o anel de vizinhos).
    private readonly Dictionary<string, int> _nivelMaximo;
    private readonly Dictionary<string, int> _totalCabos;

    public SimuladorConector(ConfiguracaoSimulador config, TimeProvider relogio)
    {
        _config = config;
        _relogio = relogio;
        _sensores = config.Sensores.ToDictionary(s => s.Endereco, StringComparer.OrdinalIgnoreCase);
        _nivelMaximo = config.Sensores.GroupBy(s => s.Silo).ToDictionary(g => g.Key, g => g.Max(s => s.Nivel));
        _totalCabos = config.Sensores.GroupBy(s => s.Silo).ToDictionary(g => g.Key, g => g.Select(s => s.Cabo).Distinct().Count());
    }

    public Task<bool> TestarLigacaoAsync(CancellationToken ct) => Task.FromResult(true);

    public Task<IReadOnlyList<LeituraBruta>> LerAsync(IReadOnlyList<string> enderecos, CancellationToken ct)
    {
        var agora = _relogio.GetUtcNow();
        var leituras = new List<LeituraBruta>(enderecos.Count);

        foreach (var endereco in enderecos)
        {
            ct.ThrowIfCancellationRequested();
            if (LerEm(endereco, agora) is { } leitura)
                leituras.Add(leitura);
        }

        return Task.FromResult<IReadOnlyList<LeituraBruta>>(leituras);
    }

    /// <summary>Gera o histórico de um sensor entre dois instantes (útil para gráficos e testes).</summary>
    public IReadOnlyList<LeituraBruta> GerarSerie(string endereco, DateTimeOffset inicio, DateTimeOffset fim, TimeSpan intervalo)
    {
        if (intervalo <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(intervalo));

        var serie = new List<LeituraBruta>();
        for (var instante = inicio; instante <= fim; instante += intervalo)
        {
            if (LerEm(endereco, instante) is { } leitura)
                serie.Add(leitura);
        }
        return serie;
    }

    /// <summary>Valor do sensor num instante, ou null se o sensor não existe ou não responde.</summary>
    public LeituraBruta? LerEm(string endereco, DateTimeOffset instante)
    {
        if (!_sensores.TryGetValue(endereco, out var sensor))
            return null;

        var avaria = _config.Cenarios
            .OfType<CenarioSensorAvariado>()
            .FirstOrDefault(a => Igual(a.Endereco, sensor.Endereco) && instante >= a.Inicio);

        double valor;
        switch (avaria?.Tipo)
        {
            case TipoAvaria.SemSinal:
                return null;
            case TipoAvaria.ValorParado:
                valor = Temperatura(sensor, avaria.Inicio); // preso no valor do momento da avaria
                break;
            case TipoAvaria.ValoresAbsurdos:
                valor = Aleatorio(sensor.Endereco, instante) > 0.5 ? 127.5 : -45.0;
                break;
            default:
                valor = Temperatura(sensor, instante);
                break;
        }

        return new LeituraBruta(sensor.Endereco, instante, Math.Round(valor, 2), QualidadeLeitura.Boa);
    }

    private double Temperatura(SensorSimulado sensor, DateTimeOffset instante) =>
        TemperaturaNormal(sensor, instante) + EfeitoDosCenarios(sensor, instante);

    /// <summary>
    /// Grão saudável: temperatura base + ciclo dia/noite (forte no topo, quase nulo no fundo) + ruído.
    /// O pico do ciclo é por volta das 15h de Luanda.
    /// </summary>
    private double TemperaturaNormal(SensorSimulado sensor, DateTimeOffset instante)
    {
        var proximidadeDoTopo = (double)sensor.Nivel / _nivelMaximo[sensor.Silo];
        var amplitude = _config.AmplitudeDiaria * proximidadeDoTopo * proximidadeDoTopo;
        var horaLocal = instante.ToOffset(FusoLuanda).TimeOfDay.TotalHours;
        var ciclo = amplitude * Math.Sin(2 * Math.PI * (horaLocal - 9) / 24);
        var ruido = (Aleatorio(sensor.Endereco, instante) * 2 - 1) * _config.Ruido;
        return _config.TemperaturaBase + ciclo + ruido;
    }

    private double EfeitoDosCenarios(SensorSimulado sensor, DateTimeOffset instante)
    {
        var efeito = 0.0;

        foreach (var pontoQuente in _config.Cenarios.OfType<CenarioPontoQuente>())
        {
            if (instante <= pontoQuente.Inicio || !_sensores.TryGetValue(pontoQuente.EnderecoOrigem, out var origem))
                continue;

            var aumento = pontoQuente.VelocidadeGrausDia * (instante - pontoQuente.Inicio).TotalDays;
            if (Igual(sensor.Endereco, origem.Endereco))
                efeito += aumento;
            else if (SaoVizinhos(sensor, origem))
                efeito += aumento * pontoQuente.FactorVizinhos;
        }

        foreach (var migracao in _config.Cenarios.OfType<CenarioMigracaoHumidade>())
        {
            var siloAfectado = migracao.Silo is null || Igual(migracao.Silo, sensor.Silo);
            if (siloAfectado && instante > migracao.Inicio && sensor.Nivel == _nivelMaximo[sensor.Silo])
                efeito += migracao.VelocidadeGrausDia * (instante - migracao.Inicio).TotalDays;
        }

        return efeito;
    }

    /// <summary>
    /// Vizinhos: mesmo silo e mesmo cabo um nível acima ou abaixo, ou cabo ao lado no mesmo nível
    /// (os cabos estão num anel, por isso o último é vizinho do primeiro).
    /// </summary>
    private bool SaoVizinhos(SensorSimulado a, SensorSimulado b)
    {
        if (!Igual(a.Silo, b.Silo))
            return false;
        if (a.Cabo == b.Cabo)
            return Math.Abs(a.Nivel - b.Nivel) == 1;
        if (a.Nivel != b.Nivel)
            return false;

        var diferenca = Math.Abs(a.Cabo - b.Cabo);
        var totalCabos = _totalCabos[a.Silo];
        return diferenca == 1 || (totalCabos > 2 && diferenca == totalCabos - 1);
    }

    /// <summary>
    /// Número pseudo-aleatório entre 0 e 1 que depende só do endereço, do minuto e da semente.
    /// Não usamos string.GetHashCode porque muda de execução para execução.
    /// </summary>
    private double Aleatorio(string endereco, DateTimeOffset instante)
    {
        const ulong primo = 1099511628211UL;
        var h = 14695981039346656037UL;

        foreach (var caracter in endereco)
        {
            h ^= char.ToUpperInvariant(caracter);
            h *= primo;
        }

        h ^= (ulong)(instante.ToUnixTimeSeconds() / 60);
        h *= primo;
        h ^= (ulong)_config.Semente;
        h *= primo;

        h ^= h >> 33;
        h *= 0xff51afd7ed558ccdUL;
        h ^= h >> 33;

        return (h >> 11) * (1.0 / (1UL << 53));
    }

    private static bool Igual(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
