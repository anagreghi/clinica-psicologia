namespace ClinicaPsicologia.Services;

public enum EstadoDeInatividade
{
    Ativo,
    /// <summary>Falta pouco para sair: a tela avisa.</summary>
    Aviso,
    /// <summary>Passou do limite: a tela encerra a sessão.</summary>
    Expirado,
}

/// <summary>
/// Conta o tempo sem uso do painel neste navegador (teclado, mouse, toque). Com 15 minutos parado, a tela sai sozinha
/// e avisa; um minuto antes, mostra um aviso. A API tem o mesmo limite, mas a tela se atualiza sozinha e manteria
/// a sessão viva no servidor com o computador largado aberto.
/// </summary>
public sealed class Inatividade(TimeProvider relogio)
{
    public static readonly TimeSpan Limite = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan Antecedencia = TimeSpan.FromMinutes(1);

    private DateTimeOffset _ultimaAtividade = relogio.GetUtcNow();

    public void RegistrarAtividade() => _ultimaAtividade = relogio.GetUtcNow();

    public EstadoDeInatividade Estado
    {
        get
        {
            var parado = relogio.GetUtcNow() - _ultimaAtividade;
            return parado >= Limite ? EstadoDeInatividade.Expirado
                : parado >= Limite - Antecedencia ? EstadoDeInatividade.Aviso
                : EstadoDeInatividade.Ativo;
        }
    }
}
