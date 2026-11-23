namespace SiloWatch.Connectors;

public enum QualidadeLeitura { Boa, Duvidosa, Ma }

/// <summary>Formato comum de uma leitura, venha ela do simulador, de um PLC ou de um servidor OPC UA.</summary>
public sealed record LeituraBruta(string Endereco, DateTimeOffset DataHora, double Valor, QualidadeLeitura Qualidade);
