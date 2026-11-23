using System.Security.Cryptography;
using System.Text;

namespace SiloWatch.Domain.Comum;

/// <summary>
/// Chaves com que cada gateway se identifica perante a API (RNF-05).
///
/// A chave em claro só é mostrada uma vez, quando é criada; a base de dados guarda apenas o hash.
/// Usamos SHA-256 (e não bcrypt/PBKDF2, como nas palavras-passe dos utilizadores) porque a chave tem
/// 256 bits aleatórios: é impossível de adivinhar por força bruta, e um hash rápido e determinístico
/// permite encontrar o gateway pela chave com um simples índice na base de dados.
/// </summary>
public static class ChaveApi
{
    public const string Prefixo = "swg_";
    public const int ComprimentoMinimo = 32;

    /// <summary>Gera uma chave nova, por exemplo "swg_3q2Kx...". O prefixo ajuda a reconhecê-la em ficheiros e logs.</summary>
    public static string Gerar() =>
        Prefixo + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');

    /// <summary>Hash SHA-256 em hexadecimal (64 caracteres).</summary>
    public static string Hash(string chave) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(chave)));

    public static void Validar(string chave)
    {
        if (string.IsNullOrWhiteSpace(chave) || chave.Length < ComprimentoMinimo)
            throw new DomainException($"A chave do gateway tem de ter pelo menos {ComprimentoMinimo} caracteres.");
    }
}
