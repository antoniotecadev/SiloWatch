using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using SiloWatch.Connectors;
using SiloWatch.Contracts;

namespace SiloWatch.Api.Tests;

/// <summary>
/// Semana 3 de ponta a ponta: leitura simulada → motor → alerta → notificação (o marco da semana),
/// ciclo de vida do alerta pela API (RF-19) e disparo da análise pela ingestão (RF-14).
/// Usa o silo S3 de Benguela (os testes de ingestão usam o S1 e o S2).
/// </summary>
[Collection(ColeccaoApi.Nome)]
public sealed class AnaliseTests(ApiFabrica api)
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = ApiGateway.OpcoesJson;

    // Só os campos de que os testes precisam.
    public sealed record AlertaItem(Guid Id, string Sensor, string Regra, string Categoria, string Severidade, string Estado,
        string Mensagem, double? VelocidadeGrausDia, double? DiasAteCritico, string? ReconhecidoPor, string? ResolvidoPor, string? Accao);
    public sealed record NotificacaoItem(string Canal, string Destino, string Estado);
    public sealed record AlertaDetalheItem(AlertaItem Alerta, List<NotificacaoItem> Notificacoes);
    public sealed record SensorItem(string Endereco, string Estado, double? Temperatura, double? VelocidadeGrausDia);
    public sealed record AnaliseItem(string Codigo, string Estado, int IndiceRisco, int SensoresValidos, List<SensorItem> Sensores);
    public sealed record CenarioItem(string Silo, string? Endereco, int LeiturasGeradas, AnaliseItem? Analise, List<AlertaItem> AlertasAbertos);
    public sealed record ResumoItem(Guid SiloId, string Codigo, string Estado, int IndiceRisco, DateTimeOffset? CalculadoEm);

    private async Task<Guid> SiloAsync(string codigo, bool lobito = false)
    {
        var (benguela, armazem) = await api.UnidadesAsync();
        var silos = await api.Cliente().GetFromJsonAsync<List<ApiFabrica.SiloItem>>(
            $"/api/unidades/{(lobito ? armazem : benguela)}/silos", Json);
        return silos!.Single(s => s.Codigo == codigo).Id;
    }

    private async Task<CenarioItem> CenarioAsync(Guid siloId, object? corpo)
    {
        var resposta = await api.Cliente().PostAsJsonAsync($"/api/demo/silos/{siloId}/cenario", corpo ?? new { }, Json);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<CenarioItem>(Json))!;
    }

    [Fact]
    public async Task Marco_da_semana_ponto_quente_vira_alerta_notificado_e_passa_a_critico_sem_duplicar()
    {
        var s3 = await SiloAsync("S3");
        var http = api.Cliente();

        // 1. Ponto quente no S3.C2.N4 há 6 dias, a 0,8 °C/dia (o guião da demonstração).
        var cenario = await CenarioAsync(s3, new { tipo = "PontoQuente" });

        Assert.Equal("S3.C2.N4", cenario.Endereco);
        Assert.Equal(48 * (96 * 6 + 1), cenario.LeiturasGeradas);
        Assert.Equal("Atencao", cenario.Analise!.Estado);
        var alerta = Assert.Single(cenario.AlertasAbertos, a => a.Sensor == "S3.C2.N4" && a.Regra == "VelocidadeSubida");
        Assert.Equal("Atencao", alerta.Severidade);
        Assert.Equal("Novo", alerta.Estado);
        Assert.InRange(alerta.VelocidadeGrausDia!.Value, 0.7, 0.9);
        Assert.InRange(alerta.DiasAteCritico!.Value, 3, 5.5);
        Assert.Contains("°C/dia", alerta.Mensagem);

        // 2. Notificado por email ao gestor e ao operador (simulado: nos testes não há servidor SMTP).
        var detalhe = await http.GetFromJsonAsync<AlertaDetalheItem>($"/api/alertas/{alerta.Id}", Json);
        Assert.Contains(detalhe!.Notificacoes, n => n.Canal == "Email" && n.Destino == "gestor@moagem-exemplo.ao");
        Assert.Contains(detalhe.Notificacoes, n => n.Canal == "Email" && n.Destino == "operador@moagem-exemplo.ao");
        Assert.DoesNotContain(detalhe.Notificacoes, n => n.Canal == "SMS"); // SMS só para Crítico

        // 3. A subida continua (8 dias): o MESMO alerta passa a Crítico (RN-10) e volta a notificar, agora também por SMS.
        var depois = await CenarioAsync(s3, new { tipo = "PontoQuente", diasDesdeInicio = 8 });
        var mesmo = Assert.Single(depois.AlertasAbertos, a => a.Sensor == "S3.C2.N4" && a.Regra == "VelocidadeSubida");
        Assert.Equal(alerta.Id, mesmo.Id);
        Assert.Equal("Critico", mesmo.Severidade);
        Assert.Equal("Critico", depois.Analise!.Estado);

        detalhe = await http.GetFromJsonAsync<AlertaDetalheItem>($"/api/alertas/{alerta.Id}", Json);
        Assert.Contains(detalhe!.Notificacoes, n => n.Canal == "SMS" && n.Estado == "Simulada");

        // 4. Repor: silo saudável, alertas resolvidos.
        var reposto = await (await http.DeleteAsync($"/api/demo/silos/{s3}/cenario")).Content.ReadFromJsonAsync<CenarioItem>(Json);
        Assert.Equal("Normal", reposto!.Analise!.Estado);
        Assert.Empty(reposto.AlertasAbertos);
    }

    [Fact]
    public async Task Ciclo_de_vida_do_alerta_pela_API_regista_quem_e_exige_a_accao_para_resolver()
    {
        var s4 = await SiloAsync("S4");
        var http = api.Cliente();
        var cenario = await CenarioAsync(s4, new { tipo = "SensorAvariado", endereco = "S4.C1.N1", avaria = "ValoresAbsurdos" });

        var alerta = Assert.Single(cenario.AlertasAbertos, a => a.Sensor == "S4.C1.N1");
        Assert.Equal("SensorAvariado", alerta.Regra);
        Assert.Equal("Tecnico", alerta.Categoria);
        var detalhe = await http.GetFromJsonAsync<AlertaDetalheItem>($"/api/alertas/{alerta.Id}", Json);
        Assert.All(detalhe!.Notificacoes, n => Assert.Equal("tecnico@tecnimil-exemplo.ao", n.Destino)); // técnico, não o operador

        // Quem reconhece vem do token, nunca do corpo do pedido.
        var operador = api.Cliente(ApiFabrica.Operador);
        var reconhecido = await (await operador.PostAsync($"/api/alertas/{alerta.Id}/reconhecer", null))
            .Content.ReadFromJsonAsync<AlertaItem>(Json);
        Assert.Equal(("Reconhecido", "Operador de Benguela"), (reconhecido!.Estado, reconhecido.ReconhecidoPor));

        // Reconhecer duas vezes → 400 em português.
        var outraVez = await operador.PostAsync($"/api/alertas/{alerta.Id}/reconhecer", null);
        Assert.Equal(HttpStatusCode.BadRequest, outraVez.StatusCode);

        var tecnico = api.Cliente(ApiFabrica.Tecnico);
        Assert.Equal(HttpStatusCode.OK, (await tecnico.PostAsync($"/api/alertas/{alerta.Id}/tratamento", null)).StatusCode);

        // Resolver sem descrever a acção → 400 (RN-09).
        var semAccao = await tecnico.PostAsJsonAsync($"/api/alertas/{alerta.Id}/resolver",
            new { accao = "Inspeccao", descricao = "" }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, semAccao.StatusCode);
        Assert.Contains("acção", await semAccao.Content.ReadAsStringAsync());

        var resolvido = await (await tecnico.PostAsJsonAsync($"/api/alertas/{alerta.Id}/resolver",
                new { accao = "Inspeccao", descricao = "Sensor substituído." }, Json))
            .Content.ReadFromJsonAsync<AlertaItem>(Json);
        Assert.Equal(("Resolvido", "Técnico TECNIMIL", "Inspeccao"), (resolvido!.Estado, resolvido.ResolvidoPor, resolvido.Accao));

        // Alerta inexistente → 404.
        Assert.Equal(HttpStatusCode.NotFound, (await operador.PostAsync($"/api/alertas/{Guid.NewGuid()}/reconhecer", null)).StatusCode);

        await http.DeleteAsync($"/api/demo/silos/{s4}/cenario");
    }

    [Fact]
    public async Task Silo_sem_leituras_fica_sem_dados_e_nao_gera_alertas()
    {
        var l1 = await SiloAsync("L1", lobito: true);

        var analise = await (await api.Cliente().PostAsync($"/api/silos/{l1}/analise", null))
            .Content.ReadFromJsonAsync<AnaliseItem>(Json);

        Assert.Equal("SemDados", analise!.Estado);
        Assert.Equal(0, analise.SensoresValidos);
        Assert.All(analise.Sensores, s => Assert.Equal("SemDados", s.Estado));
        var alertas = await api.Cliente().GetFromJsonAsync<List<AlertaItem>>($"/api/alertas?siloId={l1}", Json);
        Assert.Empty(alertas!);
    }

    [Fact]
    public async Task RF14_um_lote_recebido_dispara_a_analise_do_silo_em_segundo_plano()
    {
        var (benguela, _) = await api.UnidadesAsync();
        var s2 = await SiloAsync("S2");
        var sensores = await api.SensoresAsync(benguela, "S2");
        var antes = DateTimeOffset.UtcNow;

        var lote = new LoteLeituras(0, sensores.Select(s => new LeituraEnvio(s, DateTimeOffset.UtcNow, 24.2, QualidadeLeitura.Boa)).ToList());
        var envio = await api.ClienteGateway().PostAsJsonAsync(ApiGateway.RotaLeituras, lote, Json);
        Assert.Equal(HttpStatusCode.OK, envio.StatusCode);

        // A análise corre no MotorAnaliseWorker; damos-lhe até 15 s.
        ResumoItem? s2Analisado = null;
        for (var i = 0; i < 30 && s2Analisado is null; i++)
        {
            var resumo = await api.Cliente().GetFromJsonAsync<List<ResumoItem>>($"/api/unidades/{benguela}/analise", Json);
            s2Analisado = resumo!.SingleOrDefault(r => r.SiloId == s2 && r.CalculadoEm >= antes && r.Estado == "Normal");
            if (s2Analisado is null) await Task.Delay(500);
        }

        Assert.NotNull(s2Analisado);
        Assert.Equal(0, s2Analisado.IndiceRisco);
    }
}

/// <summary>A segunda passagem da reposição da demonstração (leituras atrasadas do gateway).</summary>
[Collection(ColeccaoApi.Nome)]
public sealed class ReposicaoDemoTests(ApiFabrica api)
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = ApiGateway.OpcoesJson;

    [Fact]
    public async Task Leitura_atrasada_do_gateway_depois_de_repor_e_limpa_pela_confirmacao()
    {
        var (benguela, _) = await api.UnidadesAsync();
        var silos = await api.Cliente().GetFromJsonAsync<List<ApiFabrica.SiloItem>>($"/api/unidades/{benguela}/silos", Json);
        var s1 = silos!.Single(s => s.Codigo == "S1").Id;
        var admin = api.Cliente();
        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync($"/api/demo/silos/{s1}/cenario")).StatusCode);

        // O gateway, ainda com a configuração antiga, envia um valor absurdo de um sensor do S1.
        var sensor = (await api.SensoresAsync(benguela, "S1"))[0];
        var lote = new LoteLeituras(0, [new LeituraEnvio(sensor, DateTimeOffset.UtcNow, 127.5, QualidadeLeitura.Boa)]);
        Assert.Equal(HttpStatusCode.OK, (await api.ClienteGateway().PostAsJsonAsync(ApiGateway.RotaLeituras, lote, Json)).StatusCode);
        await using (var scope = api.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<SiloWatch.Application.Analise.AnaliseService>().AnalisarSiloAsync(s1, default);
        var soltos = await admin.GetFromJsonAsync<List<AnaliseTests.AlertaItem>>($"/api/alertas?siloId={s1}", Json);
        Assert.Contains(soltos!, a => a.Regra == "SensorAvariado");

        // Se entretanto alguém mudou a configuração, a confirmação não faz nada.
        await using (var scope = api.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<SiloWatch.Application.Demonstracao.DemonstracaoService>()
                .ConfirmarReposicaoAsync(s1, "{\"outra\":true}", default);
        Assert.NotEmpty((await admin.GetFromJsonAsync<List<AnaliseTests.AlertaItem>>($"/api/alertas?siloId={s1}", Json))!);

        // Com a configuração esperada, resolve o alerta solto e o silo volta a Normal.
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var demo = scope.ServiceProvider.GetRequiredService<SiloWatch.Application.Demonstracao.DemonstracaoService>();
            var configuracao = await demo.ConfiguracaoDoSimuladorAsync(s1, default);
            await demo.ConfirmarReposicaoAsync(s1, configuracao!, default);
        }
        Assert.Empty((await admin.GetFromJsonAsync<List<AnaliseTests.AlertaItem>>($"/api/alertas?siloId={s1}", Json))!);
        var analise = await admin.GetFromJsonAsync<AnaliseTests.AnaliseItem>($"/api/silos/{s1}/analise", Json);
        Assert.Equal("Normal", analise!.Estado);
    }
}
