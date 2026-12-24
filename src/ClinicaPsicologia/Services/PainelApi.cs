using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClinicaPsicologia.Models;

namespace ClinicaPsicologia.Services;

public enum StatusSessao
{
    Confirmado,
    Cancelado,
}

/// <summary>Sessão como a equipe da clínica vê, com os dados do paciente.</summary>
public sealed record SessaoPainel(
    string Protocolo, StatusSessao Status, string Servico, string ProfissionalId, string Profissional,
    DateTime Inicio, DateTime Fim, Modalidade Modalidade,
    string NomePaciente, string Email, string Telefone, string? Mensagem);

/// <summary>Período em que o profissional não atende. Sem horas, é o dia inteiro.</summary>
public sealed record Bloqueio(int Id, string ProfissionalId, DateOnly De, DateOnly Ate, TimeOnly? HoraInicio, TimeOnly? HoraFim);

public sealed record NovoBloqueio(string ProfissionalId, DateOnly De, DateOnly Ate, TimeOnly? HoraInicio, TimeOnly? HoraFim);

public sealed record BloqueioCriado(Bloqueio Bloqueio, int SessoesMarcadas);

/// <summary>Passkey cadastrada por quem entrou. A API guarda só a chave pública.</summary>
public sealed record MinhaPasskey(int Id, string Nome, DateTime CriadaEmUtc, DateTime? UsadaEmUtc, bool Sincronizada);

/// <summary>A API recusou os dados; a mensagem diz o que corrigir.</summary>
public sealed class DadosRecusadosException(string mensagem) : Exception(mensagem);

/// <summary>Quem entrou. Sem profissional é a administração, que vê a agenda de todos.</summary>
/// <param name="Metodo">Como entrou: <c>senha</c> ou <c>passkey</c>.</param>
public sealed record AcessoEquipe(string Token, string? ProfissionalId, string? Usuario = null, string? Metodo = null)
{
    public bool Administrador => ProfissionalId is null;
}

/// <summary>O acesso venceu ou não existe: é preciso entrar de novo.</summary>
public sealed class AcessoNegadoException() : Exception("Sua sessão expirou. Entre de novo.");

/// <summary>A API pediu para confirmar a identidade e a confirmação não aconteceu: a ação não foi feita.</summary>
public sealed class ReautenticacaoCanceladaException()
    : Exception("A ação não foi feita porque a sua identidade não foi confirmada.");

/// <summary>
/// Rotas da equipe na clinica-api. O token fica só na memória deste objeto (nunca em localStorage nem
/// sessionStorage): recarregar a página ou fechar a aba pede para entrar de novo.
/// </summary>
public sealed class PainelApi(HttpClient? http, IPasskeysDoNavegador? passkeys = null)
{
    /// <summary>Valor de <c>type</c> no Problem Details quando a API pede a senha ou a passkey de novo.</summary>
    public const string TipoReautenticacao = "reautenticacao";

    private const string SemApi = "Não foi possível falar com a API. Tente de novo.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Falso quando o site está sem API (agenda simulada).</summary>
    public bool Disponivel => http is not null;
    public bool Autenticado => Acesso is not null;
    public AcessoEquipe? Acesso { get; private set; }

    /// <summary>
    /// Chamado quando uma ação sensível pede a senha ou a passkey de novo. A tela mostra o diálogo, confirma com
    /// <see cref="ReautenticarComSenhaAsync"/> ou <see cref="ReautenticarComPasskeyAsync"/> e devolve verdadeiro;
    /// então a ação é repetida uma vez. Falso (ou sem tela) cancela a ação.
    /// </summary>
    public Func<Task<bool>>? ConfirmarIdentidade { get; set; }

    // ---- entrada e saída ----

    /// <returns>Mensagem de erro, ou null se entrou.</returns>
    public async Task<string?> EntrarAsync(string usuario, string senha)
    {
        try
        {
            using var resposta = await http!.PostAsJsonAsync("api/painel/login", new { usuario, senha }, Json);
            if (resposta.StatusCode == HttpStatusCode.TooManyRequests)
                return await DetalheAsync(resposta) ?? "Muitas tentativas. Aguarde um minuto.";
            if (resposta.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest)
                return "Usuário ou senha incorretos.";
            resposta.EnsureSuccessStatusCode();
            Acesso = await resposta.Content.ReadFromJsonAsync<AcessoEquipe>(Json);
            return null;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException)
        {
            return SemApi;
        }
    }

    /// <summary>Entra com uma passkey do aparelho, sem digitar usuário nem senha.</summary>
    /// <returns>Mensagem de erro, ou null se entrou.</returns>
    public async Task<string?> EntrarComPasskeyAsync()
    {
        try
        {
            using var desafio = await http!.PostAsync("api/painel/passkeys/entrar/opcoes", null);
            if (desafio.StatusCode == HttpStatusCode.ServiceUnavailable)
                return "A entrada com passkey ainda não está disponível. Entre com usuário e senha.";
            if (desafio.StatusCode == HttpStatusCode.TooManyRequests)
                return "Muitas tentativas. Aguarde um minuto.";
            desafio.EnsureSuccessStatusCode();
            var opcoes = (await desafio.Content.ReadFromJsonAsync<OpcoesDePasskey>(Json))!;

            var assinatura = await Navegador.UsarAsync(opcoes.Opcoes);
            using var resposta = await http.PostAsJsonAsync("api/painel/passkeys/entrar", new { opcoes.Id, Resposta = assinatura }, Json);
            if (resposta.StatusCode == HttpStatusCode.TooManyRequests)
                return "Muitas tentativas. Aguarde um minuto.";
            if (resposta.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest)
                return "Não foi possível entrar com esta passkey. Tente de novo ou entre com usuário e senha.";
            resposta.EnsureSuccessStatusCode();
            Acesso = await resposta.Content.ReadFromJsonAsync<AcessoEquipe>(Json);
            return null;
        }
        catch (PasskeyNaoUsadaException e)
        {
            return e.Message;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException)
        {
            return SemApi;
        }
    }

    /// <summary>Esquece o token neste navegador, sem avisar a API.</summary>
    public void Sair() => Acesso = null;

    /// <summary>Encerra a sessão na API e esquece o token. Mesmo se a API não responder, o token é esquecido.</summary>
    public async Task SairAsync()
    {
        var acesso = Acesso;
        Sair();
        if (acesso is null)
            return;
        try
        {
            using var pedido = new HttpRequestMessage(HttpMethod.Post, "api/painel/sair");
            pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", acesso.Token);
            using var _ = await http!.SendAsync(pedido);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            // a sessão vence sozinha em 15 minutos sem uso
        }
    }

    /// <summary>Encerra todas as sessões de quem entrou, inclusive esta. Pode pedir confirmação de identidade.</summary>
    public async Task SairDeTodosAsync()
    {
        await EnviarAsync<object?>(HttpMethod.Post, "api/painel/sair-de-todos");
        Sair();
    }

    // ---- confirmação de identidade ----

    /// <returns>Mensagem de erro, ou null se a identidade foi confirmada.</returns>
    public async Task<string?> ReautenticarComSenhaAsync(string senha)
    {
        try
        {
            using var resposta = await EnviarCruAsync(HttpMethod.Post, "api/painel/reautenticar", new { senha });
            return await ResultadoDaConfirmacaoAsync(resposta, "Senha incorreta.");
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException)
        {
            return SemApi;
        }
    }

    /// <returns>Mensagem de erro, ou null se a identidade foi confirmada.</returns>
    public async Task<string?> ReautenticarComPasskeyAsync()
    {
        try
        {
            using var desafio = await EnviarCruAsync(HttpMethod.Post, "api/painel/passkeys/reautenticar/opcoes");
            if (desafio.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.ServiceUnavailable)
                return await DetalheAsync(desafio) ?? "Confirme com a senha.";
            if (desafio.StatusCode != HttpStatusCode.OK)
                return await ResultadoDaConfirmacaoAsync(desafio, "Não foi possível confirmar com a passkey.");
            var opcoes = (await desafio.Content.ReadFromJsonAsync<OpcoesDePasskey>(Json))!;

            var assinatura = await Navegador.UsarAsync(opcoes.Opcoes);
            using var resposta = await EnviarCruAsync(HttpMethod.Post, "api/painel/passkeys/reautenticar", new { opcoes.Id, Resposta = assinatura });
            return await ResultadoDaConfirmacaoAsync(resposta, "A passkey não foi confirmada. Tente de novo ou use a senha.");
        }
        catch (PasskeyNaoUsadaException e)
        {
            return e.Message;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException)
        {
            return SemApi;
        }
    }

    private async Task<string?> ResultadoDaConfirmacaoAsync(HttpResponseMessage resposta, string recusada)
    {
        switch (resposta.StatusCode)
        {
            case HttpStatusCode.NoContent or HttpStatusCode.OK:
                return null;
            case HttpStatusCode.Unauthorized:
                Sair();
                return new AcessoNegadoException().Message;
            case HttpStatusCode.TooManyRequests:
                return await DetalheAsync(resposta) ?? "Muitas tentativas. Aguarde alguns minutos.";
            case HttpStatusCode.BadRequest:
                return recusada;
            default:
                return SemApi;
        }
    }

    // ---- passkeys ----

    public async Task<bool> PasskeysNoNavegadorAsync() => passkeys is not null && await passkeys.DisponivelAsync();

    public async Task<IReadOnlyList<MinhaPasskey>> ListarPasskeysAsync() =>
        await EnviarAsync<List<MinhaPasskey>>(HttpMethod.Get, "api/painel/passkeys");

    /// <summary>Cria uma passkey neste aparelho e cadastra na API. Pode pedir confirmação de identidade.</summary>
    /// <exception cref="DadosRecusadosException">A API ou o navegador recusaram; a mensagem diz o motivo.</exception>
    public async Task<MinhaPasskey> CadastrarPasskeyAsync(string nome)
    {
        var opcoes = await EnviarAsync<OpcoesDePasskey>(HttpMethod.Post, "api/painel/passkeys/opcoes");
        string credencial;
        try
        {
            credencial = await Navegador.CriarAsync(opcoes.Opcoes);
        }
        catch (PasskeyNaoUsadaException e)
        {
            throw new DadosRecusadosException(e.Message);
        }
        return await EnviarAsync<MinhaPasskey>(HttpMethod.Post, "api/painel/passkeys",
            new { opcoes.Id, Nome = nome, Resposta = credencial });
    }

    /// <summary>Remove uma das minhas passkeys. Pode pedir confirmação de identidade.</summary>
    public Task RemoverPasskeyAsync(int id) => EnviarAsync<object?>(HttpMethod.Delete, $"api/painel/passkeys/{id}");

    // ---- agenda ----

    public async Task<IReadOnlyList<SessaoPainel>> ListarAsync() =>
        await EnviarAsync<List<SessaoPainel>>(HttpMethod.Get, "api/painel/agendamentos");

    /// <summary>Cancela pela clínica. Pode pedir confirmação de identidade.</summary>
    public Task<SessaoPainel> CancelarAsync(string protocolo) =>
        EnviarAsync<SessaoPainel>(HttpMethod.Post, $"api/painel/agendamentos/{Uri.EscapeDataString(protocolo)}/cancelar");

    public async Task<IReadOnlyList<Bloqueio>> ListarBloqueiosAsync() =>
        await EnviarAsync<List<Bloqueio>>(HttpMethod.Get, "api/painel/bloqueios");

    public Task<BloqueioCriado> BloquearAsync(NovoBloqueio novo) =>
        EnviarAsync<BloqueioCriado>(HttpMethod.Post, "api/painel/bloqueios", novo);

    /// <summary>Reabre os horários. Pode pedir confirmação de identidade.</summary>
    public Task DesbloquearAsync(int id) => EnviarAsync<object?>(HttpMethod.Delete, $"api/painel/bloqueios/{id}");

    // ---- envio ----

    private IPasskeysDoNavegador Navegador =>
        passkeys ?? throw new PasskeyNaoUsadaException("Este navegador não permite usar passkey. Use a senha.");

    private async Task<HttpResponseMessage> EnviarCruAsync(HttpMethod metodo, string rota, object? corpo = null)
    {
        using var pedido = new HttpRequestMessage(metodo, rota);
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Acesso?.Token);
        if (corpo is not null)
            pedido.Content = JsonContent.Create(corpo, options: Json);
        return await http!.SendAsync(pedido);
    }

    private async Task<T> EnviarAsync<T>(HttpMethod metodo, string rota, object? corpo = null, bool podeConfirmar = true)
    {
        var acesso = Acesso;
        HttpResponseMessage resposta;
        try
        {
            resposta = await EnviarCruAsync(metodo, rota, corpo);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            throw new AgendaIndisponivelException(SemApi, e);
        }

        using (resposta)
        {
            try
            {
                if (resposta.StatusCode == HttpStatusCode.Unauthorized)
                {
                    var problema = await ProblemaAsync(resposta);
                    if (problema?.Type == TipoReautenticacao)
                    {
                        // a sessão continua valendo: só esta ação precisa da senha ou da passkey de novo
                        if (podeConfirmar && ConfirmarIdentidade is { } confirmar && Acesso == acesso && await confirmar())
                            return await EnviarAsync<T>(metodo, rota, corpo, podeConfirmar: false);
                        throw new ReautenticacaoCanceladaException();
                    }
                    if (Acesso == acesso) // outra pessoa pode ter entrado enquanto a resposta vinha
                        Sair();
                    throw new AcessoNegadoException();
                }
                if (resposta.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict)
                {
                    var problema = await ProblemaAsync(resposta);
                    throw new DadosRecusadosException(
                        problema?.Errors?.Values.SelectMany(e => e).FirstOrDefault() ?? problema?.Detail ?? "Confira os dados e tente de novo.");
                }
                // bloqueio ou passkey que já não existe: o resultado pedido é o mesmo
                if (resposta.StatusCode == HttpStatusCode.NoContent || (metodo == HttpMethod.Delete && resposta.StatusCode == HttpStatusCode.NotFound))
                    return default!;
                resposta.EnsureSuccessStatusCode();
                return (await resposta.Content.ReadFromJsonAsync<T>(Json))!;
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException)
            {
                throw new AgendaIndisponivelException(SemApi, e);
            }
        }
    }

    private static async Task<ProblemaDto?> ProblemaAsync(HttpResponseMessage resposta)
    {
        try
        {
            return await resposta.Content.ReadFromJsonAsync<ProblemaDto>(Json);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return null;
        }
    }

    private static async Task<string?> DetalheAsync(HttpResponseMessage resposta) => (await ProblemaAsync(resposta))?.Detail;

    private sealed record ProblemaDto(string? Type, string? Detail, Dictionary<string, string[]>? Errors);

    private sealed record OpcoesDePasskey(string Id, string Opcoes);
}
