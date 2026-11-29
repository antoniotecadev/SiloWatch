using SiloWatch.Domain.Comum;
using SiloWatch.Domain.Entidades;
using SiloWatch.Domain.Parametros;

namespace SiloWatch.Domain.Analise;

/// <summary>
/// O motor de análise (secção 5 dos requisitos). Funções puras: recebem leituras e parâmetros e devolvem
/// um resultado. Não sabem que existe base de dados, por isso testam-se em milissegundos (RNF-14).
///
/// Para cada sensor:
///   RN-04  primeiro, ver se se pode confiar nele (sem leituras, fora da faixa, salto impossível, parado).
///          Um sensor avariado não entra nos cálculos (RF-17).
///   RN-01  temperatura actual acima dos limites absolutos.
///   RN-02  velocidade de subida (regressão linear na janela de análise) e dias até ao crítico.
///   RN-03  diferença para a média dos vizinhos.
///   O estado final é o pior de RN-01 a RN-03.
/// Para o silo:
///   RN-05  índice de risco (0–100) e estado.
/// </summary>
public static class MotorAnalise
{
    /// <summary>
    /// A velocidade só se calcula com histórico suficiente. Com poucas horas de dados, o ciclo dia/noite
    /// do topo do silo parece uma subida (ou descida) rápida e daria falsos alarmes.
    /// </summary>
    public const double CoberturaMinimaJanela = 0.75;

    public const int MinimoPontosVelocidade = 3;

    /// <summary>Quantas horas de leituras o motor precisa para aplicar todas as regras.</summary>
    public static double HorasDeHistoricoNecessarias(ParametrosAnalise p) =>
        Math.Max(p.JanelaAnaliseHoras, p.HorasSensorParado);

    public static ResultadoAnaliseSilo AnalisarSilo(
        Guid siloId, string codigo, ParametrosAnalise p, IReadOnlyList<SensorParaAnalise> sensores, DateTimeOffset agora)
    {
        // Leituras por ordem cronológica (o resto do código conta com isso).
        var ordenados = sensores
            .Select(s => s with { Leituras = s.Leituras.OrderBy(l => l.DataHora).ToList() })
            .ToList();

        var limiteSemLeitura = TimeSpan.FromMinutes(p.IntervaloLeituraMinutos * p.IntervalosSemLeituraAvaria);
        DateTimeOffset? dadosAte = ordenados
            .Where(s => s.Leituras.Count > 0)
            .Select(s => (DateTimeOffset?)s.Leituras[^1].DataHora)
            .DefaultIfEmpty(null)
            .Max();
        var semComunicacao = dadosAte is { } d && agora - d > limiteSemLeitura;
        var referencia = dadosAte ?? agora;

        // 1. RN-04 + valores de cada sensor (temperatura, velocidade, dias até ao crítico).
        var parciais = ordenados.Select(s => AvaliarSensor(s, p, referencia, limiteSemLeitura)).ToList();

        // 2. RN-03 precisa da temperatura dos vizinhos válidos, por isso vem depois.
        var temperaturas = parciais
            .Where(x => x.Estado == EstadoSensor.Normal)   // neste ponto, "Normal" = válido (ainda sem classificação)
            .ToDictionary(x => (x.Sensor.Cabo, x.Sensor.Nivel), x => x.Temperatura!.Value);
        var totalCabos = ordenados.Select(s => s.Cabo).Distinct().Count();

        var resultados = parciais.Select(x => Classificar(x, p, temperaturas, totalCabos)).ToList();

        // 3. RN-05: índice de risco do silo.
        var validos = resultados.Where(r => r.Valido).ToList();
        var atencao = validos.Count(r => r.Estado == EstadoSensor.Atencao);
        var criticos = validos.Count(r => r.Estado == EstadoSensor.Critico);
        var indice = IndiceRisco(validos.Select(r => r.Estado).ToList());

        return new ResultadoAnaliseSilo(
            siloId, codigo, agora, dadosAte, semComunicacao,
            indice,
            validos.Count == 0 ? EstadoSilo.SemDados : EstadoDoIndice(indice),
            validos.Count, atencao, criticos,
            resultados.Count(r => r.Estado == EstadoSensor.Avariado),
            resultados.Count(r => r.Estado == EstadoSensor.SemDados),
            validos.Where(r => r.DiasAteCritico is not null).Select(r => r.DiasAteCritico).Min(),
            resultados);
    }

    // ---------- RN-05 ----------

    /// <summary>
    /// IR = 0,6 × pior pontuação + 0,4 × 100 × (sensores em Atenção ou Crítico ÷ sensores válidos).
    /// Pontuação: Normal 0, Atenção 50, Crítico 100. O índice junta o pior ponto e a extensão do problema.
    /// </summary>
    public static int IndiceRisco(IReadOnlyList<EstadoSensor> estadosDosValidos)
    {
        if (estadosDosValidos.Count == 0)
            return 0;

        var pior = estadosDosValidos.Max(Pontuacao);
        var comProblema = estadosDosValidos.Count(e => e is EstadoSensor.Atencao or EstadoSensor.Critico);
        var indice = 0.6 * pior + 0.4 * 100.0 * comProblema / estadosDosValidos.Count;
        return (int)Math.Round(indice, MidpointRounding.AwayFromZero);
    }

    /// <summary>IR &lt; 30 Normal; 30–59 Atenção; ≥ 60 Crítico.</summary>
    public static EstadoSilo EstadoDoIndice(int indice) => indice switch
    {
        < 30 => EstadoSilo.Normal,
        < 60 => EstadoSilo.Atencao,
        _ => EstadoSilo.Critico
    };

    private static int Pontuacao(EstadoSensor estado) => estado switch
    {
        EstadoSensor.Critico => 100,
        EstadoSensor.Atencao => 50,
        _ => 0
    };

    // ---------- RN-03: vizinhos ----------

    /// <summary>
    /// Vizinhos: mesmo cabo um nível acima e abaixo, e cabos adjacentes ao mesmo nível.
    /// Os cabos estão num anel (ver Silo.PosicaoCabo), por isso o último é vizinho do primeiro.
    /// </summary>
    public static IEnumerable<(int Cabo, int Nivel)> Vizinhos(int cabo, int nivel, int totalCabos)
    {
        yield return (cabo, nivel - 1);
        yield return (cabo, nivel + 1);
        if (totalCabos < 2)
            yield break;

        var anterior = cabo == 1 ? totalCabos : cabo - 1;
        var seguinte = cabo == totalCabos ? 1 : cabo + 1;
        yield return (anterior, nivel);
        if (seguinte != anterior)
            yield return (seguinte, nivel);
    }

    // ---------- Passo 1: RN-04 e valores ----------

    /// <summary>Estado aqui é provisório: Normal = válido (classificado depois), Avariado ou SemDados.</summary>
    private sealed record Parcial(
        SensorParaAnalise Sensor, EstadoSensor Estado, double? Temperatura, double? Velocidade, double? Dias, Ocorrencia? Avaria);

    private static Parcial AvaliarSensor(SensorParaAnalise s, ParametrosAnalise p, DateTimeOffset referencia, TimeSpan limiteSemLeitura)
    {
        var leituras = s.Leituras;

        if (leituras.Count == 0)
        {
            // Nunca teve dados (ex.: silo sem gateway): não é uma avaria, é falta de ligação.
            if (!s.JaTeveLeituras)
                return new Parcial(s, EstadoSensor.SemDados, null, null, null, null);

            return Avariado(s, $"O sensor não envia leituras há mais de {Formato.Duracao(limiteSemLeitura)}.");
        }

        var ultima = leituras[^1];

        if (referencia - ultima.DataHora > limiteSemLeitura)
            return Avariado(s,
                $"O sensor não envia leituras há {Formato.Duracao(referencia - ultima.DataHora)} " +
                $"(os outros sensores do silo continuam a enviar). Última leitura: {Formato.DataHoraLuanda(ultima.DataHora)}.");

        if (ultima.Valor < p.FaixaMinima || ultima.Valor > p.FaixaMaxima)
            return Avariado(s,
                $"Valor fisicamente impossível: {Formato.Graus(ultima.Valor)} " +
                $"(a faixa válida é de {Formato.Graus(p.FaixaMinima)} a {Formato.Graus(p.FaixaMaxima)}).");

        if (leituras.Count >= 2)
        {
            var salto = Math.Abs(ultima.Valor - leituras[^2].Valor);
            if (salto > p.SaltoMaximo)
                return Avariado(s,
                    $"Salto impossível de {Formato.Graus(salto)} entre duas leituras seguidas " +
                    $"(máximo aceitável: {Formato.Graus(p.SaltoMaximo)}).");
        }

        var janelaParado = TimeSpan.FromHours(p.HorasSensorParado);
        var recentes = leituras.Where(l => l.DataHora >= referencia - janelaParado).ToList();
        var cobreJanela = recentes.Count >= 2 && recentes[^1].DataHora - recentes[0].DataHora >= janelaParado * 0.95;
        if (cobreJanela && recentes.Max(l => l.Valor) - recentes.Min(l => l.Valor) < p.VariacaoMinimaParado)
            return Avariado(s,
                $"O valor está parado em {Formato.Graus(ultima.Valor)} há {Formato.Duracao(janelaParado)} " +
                $"(variação inferior a {Formato.Numero(p.VariacaoMinimaParado, 2)} °C). Um sensor real oscila sempre um pouco.");

        // Válido: temperatura actual, velocidade (RN-02) e dias até ao crítico.
        var temperatura = ultima.Valor;
        var janela = TimeSpan.FromHours(p.JanelaAnaliseHoras);
        var naJanela = leituras.Where(l => l.DataHora >= referencia - janela).ToList();
        double? velocidade = null;
        if (naJanela.Count >= MinimoPontosVelocidade &&
            naJanela[^1].DataHora - naJanela[0].DataHora >= janela * CoberturaMinimaJanela)
            velocidade = Regressao.VelocidadeGrausDia(naJanela);

        return new Parcial(s, EstadoSensor.Normal, temperatura, velocidade, DiasAteCritico(temperatura, velocidade, p), null);
    }

    /// <summary>d = (T_crítico − T_actual) ÷ v, só com v &gt; 0. Se já passou o crítico, d = 0.</summary>
    public static double? DiasAteCritico(double temperatura, double? velocidade, ParametrosAnalise p)
    {
        if (velocidade is not > 0)
            return null;
        if (temperatura >= p.TemperaturaCritica)
            return 0;
        return (p.TemperaturaCritica - temperatura) / velocidade.Value;
    }

    private static Parcial Avariado(SensorParaAnalise s, string motivo) =>
        new(s, EstadoSensor.Avariado, null, null, null,
            new Ocorrencia(RegraAnalise.SensorAvariado, SeveridadeAlerta.Atencao, motivo));

    // ---------- Passo 2: RN-01, RN-02, RN-03 ----------

    private static ResultadoSensor Classificar(
        Parcial x, ParametrosAnalise p, Dictionary<(int Cabo, int Nivel), double> temperaturas, int totalCabos)
    {
        var s = x.Sensor;
        var ultimaLeitura = s.Leituras.Count > 0 ? s.Leituras[^1].DataHora : (DateTimeOffset?)null;

        if (x.Estado != EstadoSensor.Normal)
            return new ResultadoSensor(s.SensorId, s.Endereco, s.Cabo, s.Nivel, x.Estado, ultimaLeitura,
                null, null, null, null, x.Avaria is null ? [] : [x.Avaria]);

        var t = x.Temperatura!.Value;
        var ocorrencias = new List<Ocorrencia>();

        // RN-01: limite absoluto.
        if (t >= p.TemperaturaCritica)
            ocorrencias.Add(new Ocorrencia(RegraAnalise.TemperaturaAbsoluta, SeveridadeAlerta.Critico,
                $"A temperatura é {Formato.Graus(t)}, acima do limite crítico de {Formato.Graus(p.TemperaturaCritica)}."));
        else if (t >= p.TemperaturaAtencao)
            ocorrencias.Add(new Ocorrencia(RegraAnalise.TemperaturaAbsoluta, SeveridadeAlerta.Atencao,
                $"A temperatura é {Formato.Graus(t)}, acima do limite de atenção de {Formato.Graus(p.TemperaturaAtencao)} " +
                $"(o crítico é {Formato.Graus(p.TemperaturaCritica)})."));

        // RN-02: velocidade de subida.
        if (x.Velocidade is { } v)
        {
            var previsao = x.Dias is { } d && d > 0
                ? $" Ao ritmo actual, atinge {Formato.Graus(p.TemperaturaCritica)} (crítico) em {Formato.Numero(d)} dias."
                : string.Empty;

            if (v >= p.VelocidadeCritica)
                ocorrencias.Add(new Ocorrencia(RegraAnalise.VelocidadeSubida, SeveridadeAlerta.Critico,
                    $"A temperatura está a subir {Formato.Numero(v, 2)} °C/dia, acima do limite crítico de " +
                    $"{Formato.Numero(p.VelocidadeCritica, 2)} °C/dia.{previsao}"));
            else if (x.Dias is { } dias && dias <= p.DiasAteCriticoAlerta && t < p.TemperaturaCritica)
                ocorrencias.Add(new Ocorrencia(RegraAnalise.VelocidadeSubida, SeveridadeAlerta.Critico,
                    $"A temperatura está a subir {Formato.Numero(v, 2)} °C/dia e chega ao crítico " +
                    $"({Formato.Graus(p.TemperaturaCritica)}) em {Formato.Numero(dias)} dias, " +
                    $"menos do que o limite de {Formato.Numero(p.DiasAteCriticoAlerta)} dias."));
            else if (v >= p.VelocidadeAtencao)
                ocorrencias.Add(new Ocorrencia(RegraAnalise.VelocidadeSubida, SeveridadeAlerta.Atencao,
                    $"A temperatura está a subir {Formato.Numero(v, 2)} °C/dia (o limite de atenção é " +
                    $"{Formato.Numero(p.VelocidadeAtencao, 2)} °C/dia). Pode ser um ponto quente a nascer.{previsao}"));
        }

        // RN-03: comparação com os vizinhos válidos.
        var vizinhos = Vizinhos(s.Cabo, s.Nivel, totalCabos)
            .Where(temperaturas.ContainsKey)
            .Select(k => temperaturas[k])
            .ToList();
        double? mediaVizinhos = vizinhos.Count > 0 ? vizinhos.Average() : null;
        if (mediaVizinhos is { } media && t - media >= p.DeltaVizinhos)
            ocorrencias.Add(new Ocorrencia(RegraAnalise.ComparacaoVizinhos, SeveridadeAlerta.Atencao,
                $"Está {Formato.Graus(t - media)} acima da média dos {vizinhos.Count} sensores vizinhos " +
                $"({Formato.Graus(media)}). O limite é {Formato.Graus(p.DeltaVizinhos)}: o problema está localizado aqui."));

        var estado = ocorrencias.Count == 0 ? EstadoSensor.Normal
            : ocorrencias.Any(o => o.Severidade == SeveridadeAlerta.Critico) ? EstadoSensor.Critico
            : EstadoSensor.Atencao;

        return new ResultadoSensor(s.SensorId, s.Endereco, s.Cabo, s.Nivel, estado, ultimaLeitura,
            Math.Round(t, 2),
            x.Velocidade is { } vel ? Math.Round(vel, 3) : null,
            x.Dias is { } dd ? Math.Round(dd, 1) : null,
            mediaVizinhos is { } m ? Math.Round(m, 2) : null,
            ocorrencias);
    }
}
