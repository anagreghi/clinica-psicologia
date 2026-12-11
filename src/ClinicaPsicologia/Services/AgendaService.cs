using ClinicaPsicologia.Models;

namespace ClinicaPsicologia.Services;

/// <summary>Regras de agendamento: horários livres, dias disponíveis e confirmação.</summary>
public sealed class AgendaService(
    TimeProvider relogio,
    IOcupacaoAgenda ocupacao,
    IReadOnlyList<Servico> servicos,
    IReadOnlyList<Profissional> profissionais)
{
    /// <summary>Não aceita agendamento com menos de 12 horas de antecedência.</summary>
    public static readonly TimeSpan AntecedenciaMinima = TimeSpan.FromHours(12);

    /// <summary>Até quantos dias à frente a agenda fica aberta.</summary>
    public const int DiasAFrente = 21;

    /// <summary>Intervalo entre o fim de uma sessão e o início da próxima.</summary>
    public const int IntervaloMinutos = 10;

    private int _sequencial;

    public IReadOnlyList<Servico> Servicos => servicos;
    public IReadOnlyList<Profissional> Profissionais => profissionais;

    public Servico? BuscarServico(string? id) => servicos.FirstOrDefault(s => s.Id == id);
    public Profissional? BuscarProfissional(string? id) => profissionais.FirstOrDefault(p => p.Id == id);

    public IReadOnlyList<Profissional> ProfissionaisDo(string? servicoId) =>
        profissionais.Where(p => servicoId is not null && p.Atende(servicoId)).ToList();

    private DateTime Agora => relogio.GetLocalNow().DateTime;

    public IReadOnlyList<TimeOnly> HorariosLivres(string? profissionalId, string? servicoId, DateOnly data)
    {
        var profissional = BuscarProfissional(profissionalId);
        var servico = BuscarServico(servicoId);
        if (profissional is null || servico is null || !profissional.Atende(servico.Id) || Feriados.EhFeriado(data))
            return [];

        var hoje = DateOnly.FromDateTime(Agora);
        if (data > hoje.AddDays(DiasAFrente))
            return [];

        var limite = Agora + AntecedenciaMinima;
        var duracao = TimeSpan.FromMinutes(servico.DuracaoMinutos);
        var passo = duracao + TimeSpan.FromMinutes(IntervaloMinutos);
        var livres = new List<TimeOnly>();

        foreach (var janela in profissional.Expediente.Where(j => j.Dia == data.DayOfWeek))
        {
            for (var t = janela.Inicio.ToTimeSpan(); t + duracao <= janela.Fim.ToTimeSpan(); t += passo)
            {
                var horario = TimeOnly.FromTimeSpan(t);
                var inicio = data.ToDateTime(horario);
                if (inicio >= limite && !ocupacao.EstaOcupado(profissional.Id, inicio))
                    livres.Add(horario);
            }
        }

        livres.Sort();
        return livres;
    }

    public IReadOnlyList<DateOnly> DiasComHorario(string? profissionalId, string? servicoId)
    {
        var hoje = DateOnly.FromDateTime(Agora);
        return Enumerable.Range(0, DiasAFrente + 1)
            .Select(hoje.AddDays)
            .Where(dia => HorariosLivres(profissionalId, servicoId, dia).Count > 0)
            .ToList();
    }

    /// <summary>Primeiro horário livre de um serviço com qualquer profissional que o atende.</summary>
    public (Profissional Profissional, DateTime Inicio)? ProximoHorario(string servicoId)
    {
        (Profissional, DateTime)? melhor = null;
        foreach (var profissional in ProfissionaisDo(servicoId))
        {
            var dia = DiasComHorario(profissional.Id, servicoId).FirstOrDefault();
            if (dia == default)
                continue;
            var inicio = dia.ToDateTime(HorariosLivres(profissional.Id, servicoId, dia)[0]);
            if (melhor is null || inicio < melhor.Value.Item2)
                melhor = (profissional, inicio);
        }
        return melhor;
    }

    public ResultadoAgendamento Agendar(SolicitacaoAgendamento solicitacao)
    {
        var erros = new List<string>();
        var servico = BuscarServico(solicitacao.ServicoId);
        var profissional = BuscarProfissional(solicitacao.ProfissionalId);

        if (servico is null)
            erros.Add("Escolha um serviço válido.");
        if (profissional is null)
            erros.Add("Escolha um profissional válido.");
        if (servico is not null && profissional is not null && !profissional.Atende(servico.Id))
            erros.Add($"{profissional.Nome} não atende {servico.Nome}.");
        if (servico is not null && solicitacao.Modalidade == Modalidade.Online && !servico.PermiteOnline)
            erros.Add($"{servico.Nome} é feita apenas presencialmente.");
        if (erros.Count > 0)
            return ResultadoAgendamento.Falha(erros);

        if (solicitacao.Data is not { } data || solicitacao.Horario is not { } horario ||
            !HorariosLivres(profissional!.Id, servico!.Id, data).Contains(horario))
            return ResultadoAgendamento.Falha(["Esse horário não está mais disponível. Escolha outro."]);

        var inicio = data.ToDateTime(horario);
        ocupacao.Reservar(profissional.Id, inicio);
        var protocolo = $"ACL-{inicio:yyMMdd}-{++_sequencial:D4}";
        return ResultadoAgendamento.Ok(
            new Agendamento(protocolo, servico, profissional, inicio, solicitacao.Modalidade, solicitacao.Nome.Trim()));
    }
}
