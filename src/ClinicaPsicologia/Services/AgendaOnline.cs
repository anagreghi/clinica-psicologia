using ClinicaPsicologia.Models;

namespace ClinicaPsicologia.Services;

/// <summary>Horários livres de um profissional num dia.</summary>
public sealed record HorariosDoDia(string ProfissionalId, DateOnly Data, IReadOnlyList<TimeOnly> Horarios);

/// <summary>A agenda não respondeu ou respondeu algo inesperado.</summary>
public sealed class AgendaIndisponivelException(string mensagem, Exception? causa = null) : Exception(mensagem, causa);

/// <summary>De onde a página lê os horários e para onde envia os agendamentos.</summary>
public interface IAgendaOnline
{
    /// <summary>Verdadeiro quando nada é gravado de verdade (sem API configurada).</summary>
    bool Simulada { get; }

    /// <exception cref="AgendaIndisponivelException">A agenda não pôde ser consultada.</exception>
    Task<IReadOnlyList<HorariosDoDia>> DisponibilidadeAsync(string servicoId, CancellationToken ct = default);

    /// <summary>Falhas de rede ou de regra voltam como erros no resultado, sem exceção.</summary>
    Task<ResultadoAgendamento> AgendarAsync(SolicitacaoAgendamento solicitacao, CancellationToken ct = default);
}

/// <summary>Agenda de demonstração, só na memória do navegador. Usada quando não há API configurada.</summary>
public sealed class AgendaSimulada(AgendaService agenda) : IAgendaOnline
{
    public bool Simulada => true;

    public Task<IReadOnlyList<HorariosDoDia>> DisponibilidadeAsync(string servicoId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<HorariosDoDia>>(
            [.. from p in agenda.ProfissionaisDo(servicoId)
                from dia in agenda.DiasComHorario(p.Id, servicoId)
                select new HorariosDoDia(p.Id, dia, agenda.HorariosLivres(p.Id, servicoId, dia))]);

    public Task<ResultadoAgendamento> AgendarAsync(SolicitacaoAgendamento solicitacao, CancellationToken ct = default) =>
        Task.FromResult(agenda.Agendar(solicitacao));
}
