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

/// <summary>A API recusou os dados; a mensagem diz o que corrigir.</summary>
public sealed class DadosRecusadosException(string mensagem) : Exception(mensagem);

/// <summary>Quem entrou. Sem profissional é a administração, que vê a agenda de todos.</summary>
public sealed record AcessoEquipe(string Token, string? ProfissionalId)
{
    public bool Administrador => ProfissionalId is null;
}

/// <summary>O acesso venceu ou não existe: é preciso entrar de novo.</summary>
public sealed class AcessoNegadoException() : Exception("Sua sessão expirou. Entre de novo.");

/// <summary>Rotas da equipe na clinica-api. O token fica só na memória: recarregar a página pede a senha.</summary>
public sealed class PainelApi(HttpClient? http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Falso quando o site está sem API (agenda simulada).</summary>
    public bool Disponivel => http is not null;
    public bool Autenticado => Acesso is not null;
    public AcessoEquipe? Acesso { get; private set; }

    /// <returns>Mensagem de erro, ou null se entrou.</returns>
    public async Task<string?> EntrarAsync(string usuario, string senha)
    {
        try
        {
            using var resposta = await http!.PostAsJsonAsync("api/painel/login", new { usuario, senha }, Json);
            if (resposta.StatusCode == HttpStatusCode.TooManyRequests)
                return "Muitas tentativas. Aguarde um minuto.";
            if (resposta.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest)
                return "Usuário ou senha incorretos.";
            resposta.EnsureSuccessStatusCode();
            Acesso = await resposta.Content.ReadFromJsonAsync<AcessoEquipe>(Json);
            return null;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException)
        {
            return "Não foi possível falar com a API. Tente de novo.";
        }
    }

    public void Sair() => Acesso = null;

    public async Task<IReadOnlyList<SessaoPainel>> ListarAsync() =>
        await EnviarAsync<List<SessaoPainel>>(HttpMethod.Get, "api/painel/agendamentos");

    public Task<SessaoPainel> CancelarAsync(string protocolo) =>
        EnviarAsync<SessaoPainel>(HttpMethod.Post, $"api/painel/agendamentos/{Uri.EscapeDataString(protocolo)}/cancelar");

    public async Task<IReadOnlyList<Bloqueio>> ListarBloqueiosAsync() =>
        await EnviarAsync<List<Bloqueio>>(HttpMethod.Get, "api/painel/bloqueios");

    public Task<BloqueioCriado> BloquearAsync(NovoBloqueio novo) =>
        EnviarAsync<BloqueioCriado>(HttpMethod.Post, "api/painel/bloqueios", novo);

    public Task DesbloquearAsync(int id) => EnviarAsync<object?>(HttpMethod.Delete, $"api/painel/bloqueios/{id}");

    private async Task<T> EnviarAsync<T>(HttpMethod metodo, string rota, object? corpo = null)
    {
        var acesso = Acesso;
        try
        {
            using var pedido = new HttpRequestMessage(metodo, rota);
            pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", acesso?.Token);
            if (corpo is not null)
                pedido.Content = JsonContent.Create(corpo, options: Json);
            using var resposta = await http!.SendAsync(pedido);
            if (resposta.StatusCode == HttpStatusCode.Unauthorized)
            {
                if (Acesso == acesso) // outra pessoa pode ter entrado enquanto a resposta vinha
                    Sair();
                throw new AcessoNegadoException();
            }
            if (resposta.StatusCode == HttpStatusCode.BadRequest)
            {
                var problema = await resposta.Content.ReadFromJsonAsync<ProblemaDto>(Json);
                throw new DadosRecusadosException(
                    problema?.Errors?.Values.SelectMany(e => e).FirstOrDefault() ?? "Confira os dados e tente de novo.");
            }
            // bloqueio que já não existe: o resultado pedido é o mesmo
            if (resposta.StatusCode == HttpStatusCode.NoContent || (metodo == HttpMethod.Delete && resposta.StatusCode == HttpStatusCode.NotFound))
                return default!;
            resposta.EnsureSuccessStatusCode();
            return (await resposta.Content.ReadFromJsonAsync<T>(Json))!;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException)
        {
            throw new AgendaIndisponivelException("Não foi possível falar com a API. Tente de novo.", e);
        }
    }

    private sealed record ProblemaDto(Dictionary<string, string[]>? Errors);
}
