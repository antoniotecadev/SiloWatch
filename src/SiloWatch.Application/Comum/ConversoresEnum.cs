using Dominio = SiloWatch.Domain.Entidades;
using Contrato = SiloWatch.Connectors;

namespace SiloWatch.Application.Comum;

/// <summary>
/// O domínio não depende de nenhum projecto, por isso tem os seus próprios enums. Na fronteira com o
/// gateway (o contrato), convertemos de um para o outro aqui, de forma explícita.
/// </summary>
public static class ConversoresEnum
{
    public static Dominio.QualidadeLeitura ParaDominio(this Contrato.QualidadeLeitura qualidade) => qualidade switch
    {
        Contrato.QualidadeLeitura.Boa => Dominio.QualidadeLeitura.Boa,
        Contrato.QualidadeLeitura.Duvidosa => Dominio.QualidadeLeitura.Duvidosa,
        Contrato.QualidadeLeitura.Ma => Dominio.QualidadeLeitura.Ma,
        _ => throw new ArgumentOutOfRangeException(nameof(qualidade), qualidade, "Qualidade desconhecida.")
    };

    public static Contrato.TipoConector ParaContrato(this Dominio.TipoConector tipo) => tipo switch
    {
        Dominio.TipoConector.Simulador => Contrato.TipoConector.Simulador,
        Dominio.TipoConector.OpcUa => Contrato.TipoConector.OpcUa,
        Dominio.TipoConector.S7 => Contrato.TipoConector.S7,
        Dominio.TipoConector.Modbus => Contrato.TipoConector.Modbus,
        Dominio.TipoConector.Csv => Contrato.TipoConector.Csv,
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de conector desconhecido.")
    };
}
