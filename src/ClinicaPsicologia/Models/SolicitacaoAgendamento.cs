using System.ComponentModel.DataAnnotations;

namespace ClinicaPsicologia.Models;

/// <summary>Dados preenchidos no formulário de agendamento.</summary>
public sealed class SolicitacaoAgendamento
{
    [Required(ErrorMessage = "Escolha um serviço.")]
    public string? ServicoId { get; set; }

    [Required(ErrorMessage = "Escolha um profissional.")]
    public string? ProfissionalId { get; set; }

    public Modalidade Modalidade { get; set; } = Modalidade.Presencial;

    [Required(ErrorMessage = "Escolha uma data.")]
    public DateOnly? Data { get; set; }

    [Required(ErrorMessage = "Escolha um horário.")]
    public TimeOnly? Horario { get; set; }

    [Required(ErrorMessage = "Informe seu nome.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "O nome deve ter entre 3 e 100 caracteres.")]
    public string Nome { get; set; } = "";

    [Required(ErrorMessage = "Informe seu e-mail.")]
    [EmailAddress(ErrorMessage = "Informe um e-mail válido.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Informe seu telefone.")]
    [RegularExpression(@"^\(?\d{2}\)?[\s-]?9?\d{4}[\s-]?\d{4}$",
        ErrorMessage = "Informe o telefone com DDD, ex.: (43) 99999-9999.")]
    public string Telefone { get; set; } = "";

    [StringLength(500, ErrorMessage = "A mensagem pode ter no máximo 500 caracteres.")]
    public string? Mensagem { get; set; }

    [DeveSerMarcado(ErrorMessage = "É preciso concordar com o uso dos dados para o agendamento.")]
    public bool ConsentimentoLgpd { get; set; }
}

/// <summary>Exige que um campo booleano esteja marcado (ex.: aceite de termos).</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class DeveSerMarcadoAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) => value is true;
}
