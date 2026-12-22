namespace ClinicaPsicologia.Models;

public enum Modalidade
{
    Presencial,
    Online,
}

public sealed record Servico(
    string Id,
    string Nome,
    string Descricao,
    string Icone,
    int DuracaoMinutos,
    decimal Valor,
    bool PermiteOnline);

public sealed record JanelaAtendimento(DayOfWeek Dia, TimeOnly Inicio, TimeOnly Fim);

public sealed record Profissional(
    string Id,
    string Nome,
    string Registro,
    string Abordagem,
    string Bio,
    IReadOnlyList<string> ServicoIds,
    IReadOnlyList<JanelaAtendimento> Expediente)
{
    public bool Atende(string servicoId) => ServicoIds.Contains(servicoId);

    public string Iniciais =>
        string.Concat(Nome.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => p[0]));
}

public sealed record Agendamento(
    string Protocolo,
    Servico Servico,
    Profissional Profissional,
    DateTime Inicio,
    Modalidade Modalidade,
    string NomePaciente,
    string? CodigoAcesso = null);

public sealed record ResultadoAgendamento(Agendamento? Agendamento, IReadOnlyList<string> Erros)
{
    public bool Sucesso => Agendamento is not null;

    public static ResultadoAgendamento Ok(Agendamento agendamento) => new(agendamento, []);
    public static ResultadoAgendamento Falha(IReadOnlyList<string> erros) => new(null, erros);
}
