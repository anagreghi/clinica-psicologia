using System.ComponentModel.DataAnnotations;
using ClinicaPsicologia.Models;
using ClinicaPsicologia.Services;

namespace ClinicaPsicologia.Tests;

public class ValidacaoTests
{
    private static SolicitacaoAgendamento Valida() => new()
    {
        ServicoId = "individual",
        ProfissionalId = "ana",
        Data = new DateOnly(2026, 12, 14),
        Horario = new TimeOnly(8, 0),
        Nome = "Paciente Teste",
        Email = "p@teste.com",
        Telefone = "(43) 99999-9999",
        ConsentimentoLgpd = true,
    };

    private static List<string> Erros(SolicitacaoAgendamento s)
    {
        var resultados = new List<ValidationResult>();
        Validator.TryValidateObject(s, new ValidationContext(s), resultados, validateAllProperties: true);
        return resultados.SelectMany(r => r.MemberNames).ToList();
    }

    [Fact]
    public void Solicitacao_completa_e_valida() => Assert.Empty(Erros(Valida()));

    [Theory]
    [InlineData("(43) 99999-9999")]
    [InlineData("43999999999")]
    [InlineData("43 3333-4444")]
    public void Aceita_telefones_com_ddd(string telefone)
    {
        var s = Valida();
        s.Telefone = telefone;
        Assert.Empty(Erros(s));
    }

    [Theory]
    [InlineData("99999-9999")]
    [InlineData("abc")]
    public void Recusa_telefone_sem_ddd(string telefone)
    {
        var s = Valida();
        s.Telefone = telefone;
        Assert.Contains(nameof(s.Telefone), Erros(s));
    }

    [Fact]
    public void Exige_consentimento_lgpd()
    {
        var s = Valida();
        s.ConsentimentoLgpd = false;
        Assert.Contains(nameof(s.ConsentimentoLgpd), Erros(s));
    }

    [Fact]
    public void Exige_email_valido()
    {
        var s = Valida();
        s.Email = "sem-arroba";
        Assert.Contains(nameof(s.Email), Erros(s));
    }

    [Fact]
    public void Formata_valores_em_portugues()
    {
        Assert.Equal("R$ 1.234,50", Formatos.Moeda(1234.5m));
        Assert.Equal("segunda-feira, 14 de dezembro às 08:00", Formatos.DataHoraLonga(new DateTime(2026, 12, 14, 8, 0, 0)));
    }
}
