using System.Globalization;

namespace SiloWatch.Domain.Comum;

/// <summary>
/// Números e horas para mensagens em português (RNF-13): vírgula decimal e hora de Luanda.
/// Não depende da cultura do servidor (num contentor Linux pode nem existir "pt-AO").
/// </summary>
public static class Formato
{
    /// <summary>Angola não tem horário de verão: Luanda está sempre em UTC+1.</summary>
    public static readonly TimeSpan FusoLuanda = TimeSpan.FromHours(1);

    /// <summary>Ex.: Numero(28.456, 1) → "28,5".</summary>
    public static string Numero(double valor, int casas = 1) =>
        Math.Round(valor, casas).ToString("0." + new string('0', casas), CultureInfo.InvariantCulture).Replace('.', ',');

    /// <summary>Ex.: Graus(28.456) → "28,5 °C".</summary>
    public static string Graus(double valor) => $"{Numero(valor)} °C";

    /// <summary>Ex.: "29/11/2026 14:05" na hora de Luanda.</summary>
    public static string DataHoraLuanda(DateTimeOffset instante) =>
        instante.ToOffset(FusoLuanda).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Ex.: "02h00" na hora de Luanda.</summary>
    public static string HoraLuanda(DateTimeOffset instante) =>
        instante.ToOffset(FusoLuanda).ToString("HH'h'mm", CultureInfo.InvariantCulture);

    /// <summary>Ex.: "05/10/2026" na hora de Luanda.</summary>
    public static string DataLuanda(DateTimeOffset instante) =>
        instante.ToOffset(FusoLuanda).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    /// <summary>"hoje", "amanhã", "depois de amanhã" ou a data, contando os dias em Luanda.</summary>
    public static string DiaRelativo(DateTimeOffset instante, DateTimeOffset agora)
    {
        var dias = (instante.ToOffset(FusoLuanda).Date - agora.ToOffset(FusoLuanda).Date).Days;
        return dias switch
        {
            0 => "hoje",
            1 => "amanhã",
            2 => "depois de amanhã",
            _ => $"a {DataLuanda(instante)}"
        };
    }

    /// <summary>Ex.: Kwanzas(33600000) → "33 600 000 Kz" (separador de milhares angolano: espaço).</summary>
    public static string Kwanzas(decimal valor)
    {
        var digitos = Math.Round(valor, 0).ToString("#,0", CultureInfo.InvariantCulture).Replace(',', ' ');
        return $"{digitos} Kz";
    }

    /// <summary>Ex.: Duracao(95 min) → "1 h 35 min".</summary>
    public static string Duracao(TimeSpan duracao)
    {
        if (duracao.TotalMinutes < 60)
            return $"{Math.Max(0, (int)duracao.TotalMinutes)} min";
        if (duracao.TotalHours < 48)
            return duracao.Minutes == 0 ? $"{(int)duracao.TotalHours} h" : $"{(int)duracao.TotalHours} h {duracao.Minutes} min";
        return $"{Numero(duracao.TotalDays)} dias";
    }
}
