using System.Net;
using System.Text;
using System.Text.Json;
using ClinicaPsicologia.Data;
using ClinicaPsicologia.Models;
using ClinicaPsicologia.Services;

namespace ClinicaPsicologia.Tests;

public class AgendaApiTests
{
    private sealed class ServidorFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public string? Url { get; private set; }
        public string? Corpo { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken ct)
        {
            Url = pedido.RequestUri!.ToString();
            Corpo = pedido.Content is null ? null : await pedido.Content.ReadAsStringAsync(ct);
            return responder(pedido);
        }
    }

    private static ServidorFalso Responde(HttpStatusCode status, string json = "") => new(_ => new HttpResponseMessage(status)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json"),
    });

    private static AgendaApi Criar(HttpMessageHandler servidor) => new(
        new HttpClient(servidor) { BaseAddress = new Uri("https://api.teste/") },
        new AgendaService(TimeProvider.System, new OcupacaoSimulada(), DadosClinica.Servicos, DadosClinica.Profissionais));

    private static SolicitacaoAgendamento Pedido() => new()
    {
        ServicoId = "casal",
        ProfissionalId = "marina",
        Data = new DateOnly(2026, 12, 16),
        Horario = new TimeOnly(14, 0),
        Modalidade = Modalidade.Online,
        Nome = "Paciente Teste",
        Email = "p@teste.com",
        Telefone = "(43) 99999-9999",
        ConsentimentoLgpd = true,
    };

    [Fact]
    public async Task Le_a_disponibilidade_por_profissional_e_dia()
    {
        var servidor = Responde(HttpStatusCode.OK, """
            {"servicoId":"casal","duracaoMinutos":80,"dias":[{"data":"2026-12-16","diaSemana":"Wednesday",
             "profissionais":[{"profissionalId":"marina","nome":"Marina Costa","horarios":["08:00","14:00"]}]}]}
            """);

        var dia = Assert.Single(await Criar(servidor).DisponibilidadeAsync("casal"));

        Assert.Equal("https://api.teste/api/disponibilidade?servicoId=casal", servidor.Url);
        Assert.Equal("marina", dia.ProfissionalId);
        Assert.Equal(new DateOnly(2026, 12, 16), dia.Data);
        Assert.Equal([new(8, 0), new(14, 0)], dia.Horarios);
    }

    [Fact]
    public async Task Envia_o_pedido_e_devolve_protocolo_e_codigo()
    {
        var servidor = Responde(HttpStatusCode.Created, """
            {"agendamento":{"protocolo":"ACL-261216-AB2C","status":"Confirmado","profissionalId":"marina",
             "inicio":"2026-12-16T14:00:00","modalidade":"Online","nomePaciente":"Paciente Teste"},
             "codigoAcesso":"ABCD2345","aviso":""}
            """);

        var resultado = await Criar(servidor).AgendarAsync(Pedido());

        Assert.Equal("ACL-261216-AB2C", resultado.Agendamento!.Protocolo);
        Assert.Equal("ABCD2345", resultado.Agendamento.CodigoAcesso);
        Assert.Equal("Terapia de casal", resultado.Agendamento.Servico.Nome);

        using var corpo = JsonDocument.Parse(servidor.Corpo!);
        // sem fuso: a API trata como horário local da clínica
        Assert.Equal("2026-12-16T14:00:00", corpo.RootElement.GetProperty("inicio").GetString());
        Assert.Equal("Online", corpo.RootElement.GetProperty("modalidade").GetString());
        Assert.True(corpo.RootElement.GetProperty("consentimentoLgpd").GetBoolean());
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, "não está mais disponível")]
    [InlineData(HttpStatusCode.TooManyRequests, "Aguarde um minuto")]
    [InlineData(HttpStatusCode.InternalServerError, "Não recebemos a confirmação")]
    public async Task Traduz_as_recusas_da_api(HttpStatusCode status, string trecho)
    {
        var resultado = await Criar(Responde(status, "{}")).AgendarAsync(Pedido());

        Assert.False(resultado.Sucesso);
        Assert.Contains(trecho, Assert.Single(resultado.Erros));
    }

    [Fact]
    public async Task Mostra_os_erros_de_validacao_da_api()
    {
        var servidor = Responde(HttpStatusCode.BadRequest, """{"errors":{"Email":["Informe um e-mail válido."]}}""");
        Assert.Equal(["Informe um e-mail válido."], (await Criar(servidor).AgendarAsync(Pedido())).Erros);
    }

    [Fact]
    public async Task Sem_conexao_nao_simula_agendamento()
    {
        var agenda = Criar(new ServidorFalso(_ => throw new HttpRequestException("sem rede")));

        await Assert.ThrowsAsync<AgendaIndisponivelException>(() => agenda.DisponibilidadeAsync("casal"));
        Assert.False((await agenda.AgendarAsync(Pedido())).Sucesso);
    }
}
