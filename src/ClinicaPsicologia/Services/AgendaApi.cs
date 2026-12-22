using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClinicaPsicologia.Models;

namespace ClinicaPsicologia.Services;

/// <summary>Agenda real: consulta e grava na clinica-api (https://github.com/anagreghi/clinica-api).</summary>
public sealed class AgendaApi(HttpClient http, AgendaService catalogo) : IAgendaOnline
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public bool Simulada => false;

    public async Task<IReadOnlyList<HorariosDoDia>> DisponibilidadeAsync(string servicoId, CancellationToken ct = default)
    {
        try
        {
            var resposta = await http.GetFromJsonAsync<DisponibilidadeDto>(
                $"api/disponibilidade?servicoId={Uri.EscapeDataString(servicoId)}", Json, ct);

            return [.. from dia in resposta!.Dias
                       from p in dia.Profissionais
                       select new HorariosDoDia(p.ProfissionalId, dia.Data, p.Horarios)];
        }
        catch (Exception e) when (FalhaDeComunicacao(e, ct))
        {
            throw new AgendaIndisponivelException("Não foi possível carregar os horários.", e);
        }
    }

    public async Task<ResultadoAgendamento> AgendarAsync(SolicitacaoAgendamento s, CancellationToken ct = default)
    {
        // horário local da clínica, sem fuso: é o formato que a API espera
        var pedido = new NovoAgendamentoDto(
            s.ServicoId!, s.ProfissionalId!, s.Data!.Value.ToDateTime(s.Horario!.Value), s.Modalidade,
            s.Nome, s.Email, s.Telefone, s.Mensagem, s.ConsentimentoLgpd);

        try
        {
            using var resposta = await http.PostAsJsonAsync("api/agendamentos", pedido, Json, ct);
            switch (resposta.StatusCode)
            {
                case HttpStatusCode.Created:
                    var criado = (await resposta.Content.ReadFromJsonAsync<CriadoDto>(Json, ct))!;
                    var a = criado.Agendamento;
                    return ResultadoAgendamento.Ok(new Agendamento(
                        a.Protocolo, catalogo.BuscarServico(s.ServicoId)!, catalogo.BuscarProfissional(a.ProfissionalId)!,
                        a.Inicio, a.Modalidade, a.NomePaciente, criado.CodigoAcesso));

                case HttpStatusCode.Conflict:
                    return ResultadoAgendamento.Falha(["Esse horário não está mais disponível. Escolha outro."]);

                case HttpStatusCode.TooManyRequests:
                    return ResultadoAgendamento.Falha(["Muitas tentativas seguidas. Aguarde um minuto e tente de novo."]);

                case HttpStatusCode.BadRequest:
                    var problema = await resposta.Content.ReadFromJsonAsync<ProblemaDto>(Json, ct);
                    var erros = problema?.Errors?.Values.SelectMany(e => e).ToList() ?? [];
                    return ResultadoAgendamento.Falha(erros.Count > 0 ? erros : ["Confira os dados e tente de novo."]);

                default:
                    return SemConfirmacao();
            }
        }
        catch (Exception e) when (FalhaDeComunicacao(e, ct))
        {
            return SemConfirmacao();
        }
    }

    // a reserva pode ter sido gravada e só a resposta ter se perdido: não afirma que falhou
    private static ResultadoAgendamento SemConfirmacao() => ResultadoAgendamento.Falha(
        ["Não recebemos a confirmação da clínica. Se o horário sumiu da lista, ele pode ter sido reservado."]);

    // HttpClient sinaliza tempo esgotado com TaskCanceledException; cancelamento pedido por quem chamou não é falha
    private static bool FalhaDeComunicacao(Exception e, CancellationToken ct) =>
        e is HttpRequestException or JsonException || (e is OperationCanceledException && !ct.IsCancellationRequested);

    // ---- contratos da API (só os campos usados aqui) ----
    private sealed record DisponibilidadeDto(IReadOnlyList<DiaDto> Dias);
    private sealed record DiaDto(DateOnly Data, IReadOnlyList<ProfissionalDto> Profissionais);
    private sealed record ProfissionalDto(string ProfissionalId, IReadOnlyList<TimeOnly> Horarios);
    private sealed record NovoAgendamentoDto(
        string ServicoId, string ProfissionalId, DateTime Inicio, Modalidade Modalidade,
        string Nome, string Email, string Telefone, string? Mensagem, bool ConsentimentoLgpd);
    private sealed record CriadoDto(AgendamentoDto Agendamento, string CodigoAcesso);
    private sealed record AgendamentoDto(
        string Protocolo, string ProfissionalId, DateTime Inicio, Modalidade Modalidade, string NomePaciente);
    private sealed record ProblemaDto(Dictionary<string, string[]>? Errors);
}
