using ClinicaPsicologia.Services;

namespace ClinicaPsicologia.Tests;

public class InatividadeTests
{
    private sealed class RelogioFalso : TimeProvider
    {
        private DateTimeOffset _agora = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        public void Avancar(TimeSpan tempo) => _agora += tempo;
        public override DateTimeOffset GetUtcNow() => _agora;
    }

    [Fact]
    public void Avisa_um_minuto_antes_e_expira_com_15_minutos_parado()
    {
        var relogio = new RelogioFalso();
        var inatividade = new Inatividade(relogio);

        relogio.Avancar(TimeSpan.FromMinutes(13));
        Assert.Equal(EstadoDeInatividade.Ativo, inatividade.Estado);
        relogio.Avancar(TimeSpan.FromMinutes(1));
        Assert.Equal(EstadoDeInatividade.Aviso, inatividade.Estado);
        relogio.Avancar(TimeSpan.FromMinutes(1));
        Assert.Equal(EstadoDeInatividade.Expirado, inatividade.Estado);
    }

    [Fact]
    public void Usar_o_painel_zera_a_contagem()
    {
        var relogio = new RelogioFalso();
        var inatividade = new Inatividade(relogio);

        relogio.Avancar(TimeSpan.FromMinutes(14) + TimeSpan.FromSeconds(30));
        Assert.Equal(EstadoDeInatividade.Aviso, inatividade.Estado);
        inatividade.RegistrarAtividade();
        Assert.Equal(EstadoDeInatividade.Ativo, inatividade.Estado);
        relogio.Avancar(TimeSpan.FromMinutes(14));
        Assert.Equal(EstadoDeInatividade.Aviso, inatividade.Estado);
    }
}
