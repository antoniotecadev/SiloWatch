using SiloWatch.Gateway.Conectores;

namespace SiloWatch.Gateway;

/// <summary>
/// Comando "testar" (HU-09): dotnet run --project src/SiloWatch.Gateway -- testar
///
/// Porque é que o teste corre no gateway e não na API? Porque só o gateway está dentro da rede da
/// fábrica. A API nunca consegue (nem deve conseguir) ligar-se a um PLC: isso violaria o RNF-02.
/// O comando pede a configuração, testa cada conector, lê um valor e mostra-o. Não grava nada.
/// </summary>
public static class TesteLigacao
{
    public static async Task<int> ExecutarAsync(IServiceProvider servicos, CancellationToken ct)
    {
        var gestor = servicos.GetRequiredService<GestorConfiguracao>();
        await gestor.ActualizarSeNecessarioAsync(ct, forcar: true);

        if (gestor.Actual is null)
        {
            Console.WriteLine("FALHOU: não foi possível obter a configuração (nem da API, nem da cópia local).");
            return 1;
        }

        Console.WriteLine($"Gateway: {gestor.Actual.Nome} ({gestor.Actual.Unidade})");
        if (gestor.Conectores.Count == 0)
            Console.WriteLine("Não há conectores activos. Active um na API: POST /api/conectores/{id}/activar");

        var tudoBem = true;
        foreach (var c in gestor.Conectores)
        {
            Console.Write($"- {c.Nome} [{c.Tipo}], {c.Enderecos.Count} sensores: ");
            if (!await c.Conector.TestarLigacaoAsync(ct))
            {
                Console.WriteLine("SEM LIGAÇÃO");
                tudoBem = false;
                continue;
            }

            var primeiro = c.Enderecos.FirstOrDefault();
            if (primeiro is null)
            {
                Console.WriteLine("ligado, mas sem sensores mapeados");
                continue;
            }

            var leituras = await c.Conector.LerAsync([primeiro], ct);
            Console.WriteLine(leituras.Count == 0
                ? $"ligado, mas '{primeiro}' não devolveu valor"
                : $"OK, {primeiro} = {leituras[0].Valor:0.00} ({leituras[0].Qualidade})");
            tudoBem &= leituras.Count > 0;
        }

        return tudoBem ? 0 : 1;
    }
}
