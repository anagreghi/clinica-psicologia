using Microsoft.JSInterop;

namespace ClinicaPsicologia.Services;

/// <summary>WebAuthn do navegador (<c>navigator.credentials</c>). Nos testes, um autenticador falso.</summary>
public interface IPasskeysDoNavegador
{
    Task<bool> DisponivelAsync();

    /// <summary>Cria uma passkey para as opções (JSON) vindas da API e devolve a resposta do autenticador (JSON).</summary>
    /// <exception cref="PasskeyNaoUsadaException">A pessoa cancelou, o tempo acabou ou o aparelho recusou.</exception>
    Task<string> CriarAsync(string opcoes);

    /// <summary>Assina o desafio com uma passkey existente e devolve a resposta do autenticador (JSON).</summary>
    /// <exception cref="PasskeyNaoUsadaException">A pessoa cancelou, o tempo acabou ou o aparelho recusou.</exception>
    Task<string> UsarAsync(string opcoes);
}

/// <summary>A passkey não foi usada; a mensagem diz o que fazer.</summary>
public sealed class PasskeyNaoUsadaException(string mensagem, Exception? causa = null) : Exception(mensagem, causa);

/// <summary>Chama o WebAuthn pelo módulo <c>wwwroot/js/passkeys.js</c> (sem script inline, por causa da CSP).</summary>
public sealed class PasskeysDoNavegador(IJSRuntime js) : IPasskeysDoNavegador
{
    private IJSObjectReference? _modulo;

    public async Task<bool> DisponivelAsync()
    {
        try
        {
            return await (await ModuloAsync()).InvokeAsync<bool>("disponivel");
        }
        catch (JSException)
        {
            return false;
        }
    }

    public Task<string> CriarAsync(string opcoes) => ChamarAsync("criar", opcoes);

    public Task<string> UsarAsync(string opcoes) => ChamarAsync("obter", opcoes);

    private async Task<string> ChamarAsync(string funcao, string opcoes)
    {
        try
        {
            return await (await ModuloAsync()).InvokeAsync<string>(funcao, opcoes);
        }
        catch (JSException e)
        {
            // NotAllowedError: a pessoa cancelou ou o tempo acabou; InvalidStateError: aparelho já cadastrado
            throw new PasskeyNaoUsadaException(e.Message.Contains("InvalidStateError", StringComparison.Ordinal)
                ? "Este aparelho já tem uma passkey cadastrada para você."
                : "A passkey não foi usada. Tente de novo ou use a senha.", e);
        }
    }

    private async Task<IJSObjectReference> ModuloAsync() =>
        _modulo ??= await js.InvokeAsync<IJSObjectReference>("import", "./js/passkeys.js");
}
