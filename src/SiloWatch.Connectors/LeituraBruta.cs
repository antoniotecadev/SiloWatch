namespace SiloWatch.Connectors;

/// <summary>Confiança na leitura. "Ma" = o equipamento disse que o valor não presta.</summary>
public enum QualidadeLeitura { Boa, Duvidosa, Ma }

/// <summary>Tipos de fonte de dados suportados. S7, Modbus e Csv ficam para a versão 2.</summary>
public enum TipoConector { Simulador, OpcUa, S7, Modbus, Csv }

/// <summary>Formato comum de uma leitura, venha ela do simulador, de um PLC ou de um servidor OPC UA.</summary>
public sealed record LeituraBruta(string Endereco, DateTimeOffset DataHora, double Valor, QualidadeLeitura Qualidade);
