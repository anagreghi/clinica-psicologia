using ClinicaPsicologia.Models;
using ClinicaPsicologia.Services;

namespace ClinicaPsicologia.Tests;

public class AgendaServiceTests
{
    // quinta-feira, 10/12/2026, 9h
    private static readonly DateTimeOffset Agora = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Segunda = new(2026, 12, 14);

    private static readonly Servico Individual = new("individual", "Psicoterapia individual", "", "", 50, 180m, true);
    private static readonly Servico Infantil = new("infantil", "Psicologia infantil", "", "", 50, 190m, false);
    private static readonly Servico Casal = new("casal", "Terapia de casal", "", "", 80, 260m, true);

    private static readonly Profissional Ana = new("ana", "Ana Souza", "CRP", "TCC", "",
        ["individual", "infantil"],
        [new(DayOfWeek.Monday, new(8, 0), new(12, 0)), new(DayOfWeek.Friday, new(8, 0), new(12, 0))]);

    private static AgendaService Criar(IOcupacaoAgenda? ocupacao = null, DateTimeOffset? agora = null) =>
        new(new RelogioFixo(agora ?? Agora), ocupacao ?? new SemOcupacao(), [Individual, Infantil, Casal], [Ana]);

    private static SolicitacaoAgendamento Pedido(string servico = "individual", DateOnly? data = null,
        TimeOnly? hora = null, Modalidade modalidade = Modalidade.Presencial) => new()
    {
        ServicoId = servico,
        ProfissionalId = "ana",
        Data = data ?? Segunda,
        Horario = hora ?? new TimeOnly(8, 0),
        Modalidade = modalidade,
        Nome = "  Paciente Teste ",
        Email = "p@teste.com",
        Telefone = "(43) 99999-9999",
        ConsentimentoLgpd = true,
    };

    [Fact]
    public void Gera_horarios_respeitando_duracao_e_intervalo()
    {
        // 50 min + 10 de intervalo, das 8h às 12h → 8, 9, 10, 11 (11:00–11:50 cabe)
        var horarios = Criar().HorariosLivres("ana", "individual", Segunda);
        Assert.Equal([new(8, 0), new(9, 0), new(10, 0), new(11, 0)], horarios);
    }

    [Fact]
    public void Nao_gera_horario_em_dia_sem_expediente() =>
        Assert.Empty(Criar().HorariosLivres("ana", "individual", Segunda.AddDays(1)));

    [Fact]
    public void Nao_gera_horario_em_feriado() =>
        Assert.Empty(Criar().HorariosLivres("ana", "individual", new DateOnly(2026, 12, 25)));

    [Fact]
    public void Respeita_antecedencia_minima()
    {
        // agora: sexta 11/12 às 7h → horários de hoje antes das 19h ficam bloqueados
        var agenda = Criar(agora: new DateTimeOffset(2026, 12, 11, 7, 0, 0, TimeSpan.Zero));
        Assert.Empty(agenda.HorariosLivres("ana", "individual", new DateOnly(2026, 12, 11)));
    }

    [Fact]
    public void Nao_abre_agenda_alem_do_limite()
    {
        var limite = DateOnly.FromDateTime(Agora.DateTime).AddDays(AgendaService.DiasAFrente + 7);
        while (limite.DayOfWeek != DayOfWeek.Monday) limite = limite.AddDays(1);
        Assert.Empty(Criar().HorariosLivres("ana", "individual", limite));
    }

    [Fact]
    public void Profissional_nao_atende_servico_fora_da_lista() =>
        Assert.Empty(Criar().HorariosLivres("ana", "casal", Segunda));

    [Fact]
    public void Horario_ocupado_nao_aparece()
    {
        var ocupacao = new SemOcupacao();
        ocupacao.Reservar("ana", Segunda.ToDateTime(new TimeOnly(9, 0)));
        Assert.DoesNotContain(new TimeOnly(9, 0), Criar(ocupacao).HorariosLivres("ana", "individual", Segunda));
    }

    [Fact]
    public void Agendar_confirma_e_reserva_o_horario()
    {
        var agenda = Criar();
        var resultado = agenda.Agendar(Pedido());

        Assert.True(resultado.Sucesso);
        Assert.Equal("Paciente Teste", resultado.Agendamento!.NomePaciente);
        Assert.StartsWith("ACL-261214-", resultado.Agendamento.Protocolo);
        Assert.DoesNotContain(new TimeOnly(8, 0), agenda.HorariosLivres("ana", "individual", Segunda));
    }

    [Fact]
    public void Nao_agenda_o_mesmo_horario_duas_vezes()
    {
        var agenda = Criar();
        Assert.True(agenda.Agendar(Pedido()).Sucesso);

        var segundo = agenda.Agendar(Pedido());
        Assert.False(segundo.Sucesso);
        Assert.Contains("não está mais disponível", segundo.Erros.Single());
    }

    [Fact]
    public void Nao_agenda_horario_fora_da_grade() =>
        Assert.False(Criar().Agendar(Pedido(hora: new TimeOnly(8, 30))).Sucesso);

    [Fact]
    public void Servico_somente_presencial_recusa_online()
    {
        var resultado = Criar().Agendar(Pedido("infantil", modalidade: Modalidade.Online));
        Assert.False(resultado.Sucesso);
        Assert.Contains("apenas presencialmente", resultado.Erros.Single());
    }

    [Fact]
    public void Dias_com_horario_lista_so_segundas_e_sextas_uteis()
    {
        var dias = Criar().DiasComHorario("ana", "individual");
        Assert.NotEmpty(dias);
        Assert.All(dias, d => Assert.Contains(d.DayOfWeek, new[] { DayOfWeek.Monday, DayOfWeek.Friday }));
        Assert.DoesNotContain(new DateOnly(2026, 12, 25), dias);
    }

    [Fact]
    public void Proximo_horario_e_o_primeiro_livre()
    {
        var proximo = Criar().ProximoHorario("individual");
        Assert.NotNull(proximo);
        Assert.Equal(new DateTime(2026, 12, 11, 8, 0, 0), proximo.Value.Inicio);
    }

    private sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private sealed class SemOcupacao : IOcupacaoAgenda
    {
        private readonly HashSet<(string, DateTime)> _reservas = [];
        public bool EstaOcupado(string profissionalId, DateTime inicio) => _reservas.Contains((profissionalId, inicio));
        public void Reservar(string profissionalId, DateTime inicio) => _reservas.Add((profissionalId, inicio));
    }
}
