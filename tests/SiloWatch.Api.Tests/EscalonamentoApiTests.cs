using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using SiloWatch.Application.Alertas;
using SiloWatch.Contracts;

namespace SiloWatch.Api.Tests;

/// <summary>RN-11 / RF-22 de ponta a ponta, sem esperar horas: o serviço recebe um relógio adiantado.</summary>
[Collection(ColeccaoApi.Nome)]
public sealed class EscalonamentoApiTests(ApiFabrica api)
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = ApiGateway.OpcoesJson;

    /// <summary>O relógio do sistema, adiantado umas horas.</summary>
    private sealed class RelogioAdiantado(TimeSpan desvio) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => System.GetUtcNow() + desvio;
    }

    public sealed record AlertaItem(Guid Id, string Sensor, string Regra, string Severidade, string Estado, string NivelEscalonamento,
        DateTimeOffset? CriticoDesde, DateTimeOffset? EscaladoEm);
    public sealed record NotificacaoItem(string Canal, string Destino, string Assunto);
    public sealed record DetalheItem(AlertaItem Alerta, List<NotificacaoItem> Notificacoes);
    public sealed record CenarioItem(List<AlertaItem> AlertasAbertos);

    private async Task<int> VerificarDaquiAAsync(double horas)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var servico = ActivatorUtilities.CreateInstance<EscalonamentoService>(scope.ServiceProvider,
            (TimeProvider)new RelogioAdiantado(TimeSpan.FromHours(horas)));
        return await servico.VerificarAsync(default);
    }

    [Fact]
    public async Task Critico_sem_reconhecimento_vai_ao_Gestor_as_2h_e_ao_Director_as_6h_e_reconhecer_para()
    {
        var (benguela, _) = await api.UnidadesAsync();
        var silos = await api.Cliente().GetFromJsonAsync<List<ApiFabrica.SiloItem>>($"/api/unidades/{benguela}/silos", Json);
        var s4 = silos!.Single(s => s.Codigo == "S4").Id;
        var admin = api.Cliente();

        try
        {
            // Ponto quente há 8 dias: o alerta de velocidade nasce logo Crítico.
            var cenario = await (await admin.PostAsJsonAsync($"/api/demo/silos/{s4}/cenario", new { tipo = "PontoQuente", diasDesdeInicio = 8 }, Json))
                .Content.ReadFromJsonAsync<CenarioItem>(Json);
            var critico = cenario!.AlertasAbertos.First(a => a.Severidade == "Critico" && a.Regra == "VelocidadeSubida");
            Assert.Equal("Nenhum", critico.NivelEscalonamento);
            Assert.NotNull(critico.CriticoDesde);

            // Ainda não passaram 2 h: nada.
            await VerificarDaquiAAsync(1);
            Assert.Equal("Nenhum", (await Detalhe(critico.Id)).Alerta.NivelEscalonamento);

            // 2 h sem reconhecimento: vai ao Gestor, com um assunto que diz que é escalonamento.
            Assert.True(await VerificarDaquiAAsync(2.1) >= 1);
            var depoisGestor = await Detalhe(critico.Id);
            Assert.Equal("Gestor", depoisGestor.Alerta.NivelEscalonamento);
            Assert.Contains(depoisGestor.Notificacoes, n =>
                n.Destino == "gestor@moagem-exemplo.ao" && n.Canal == "Email" && n.Assunto.Contains("ESCALONAMENTO"));
            Assert.DoesNotContain(depoisGestor.Notificacoes, n => n.Destino == "director@moagem-exemplo.ao");

            // 6 h: vai ao Director (só uma vez).
            await VerificarDaquiAAsync(6.1);
            await VerificarDaquiAAsync(7);
            var depoisDirector = await Detalhe(critico.Id);
            Assert.Equal("Director", depoisDirector.Alerta.NivelEscalonamento);
            Assert.Single(depoisDirector.Notificacoes, n => n.Destino == "director@moagem-exemplo.ao" && n.Canal == "Email");

            // Outro alerta crítico do mesmo silo, reconhecido a tempo, nunca é escalado.
            var outro = cenario.AlertasAbertos.FirstOrDefault(a => a.Severidade == "Critico" && a.Id != critico.Id);
            if (outro is not null && (await Detalhe(outro.Id)).Alerta.NivelEscalonamento == "Nenhum")
            {
                Assert.Equal(HttpStatusCode.OK, (await api.Cliente(ApiFabrica.Operador).PostAsync($"/api/alertas/{outro.Id}/reconhecer", null)).StatusCode);
                await VerificarDaquiAAsync(10);
                Assert.Equal("Nenhum", (await Detalhe(outro.Id)).Alerta.NivelEscalonamento);
            }
        }
        finally
        {
            await admin.DeleteAsync($"/api/demo/silos/{s4}/cenario");
        }
    }

    private async Task<DetalheItem> Detalhe(Guid alertaId) =>
        (await api.Cliente().GetFromJsonAsync<DetalheItem>($"/api/alertas/{alertaId}", Json))!;
}
