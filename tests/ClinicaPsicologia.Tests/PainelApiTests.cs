using System.Net;
using System.Text;
using System.Text.Json;
using ClinicaPsicologia.Services;

namespace ClinicaPsicologia.Tests;

public class PainelApiTests
{
    private const string Token = "token-de-teste";
    private const string Reautenticacao =
        """{"type":"reautenticacao","title":"Confirmação de identidade necessária","status":401,"codigo":"reautenticacao"}""";

    /// <summary>API simulada: cada pedido recebe a próxima resposta da fila (ou a resposta fixa).</summary>
    private sealed class ServidorFalso(Func<HttpRequestMessage, int, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<(HttpMethod Metodo, string Url, string? Autorizacao, string? Corpo)> Pedidos { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken ct)
        {
            Pedidos.Add((pedido.Method, pedido.RequestUri!.AbsolutePath, pedido.Headers.Authorization?.ToString(),
                pedido.Content is null ? null : await pedido.Content.ReadAsStringAsync(ct)));
            return responder(pedido, Pedidos.Count);
        }
    }

    private sealed class NavegadorFalso : IPasskeysDoNavegador
    {
        public List<string> Opcoes { get; } = [];
        public bool Cancelar { get; set; }

        public Task<bool> DisponivelAsync() => Task.FromResult(true);

        public Task<string> CriarAsync(string opcoes) => Responder(opcoes, """{"tipo":"criada"}""");

        public Task<string> UsarAsync(string opcoes) => Responder(opcoes, """{"tipo":"assinada"}""");

        private Task<string> Responder(string opcoes, string resposta)
        {
            Opcoes.Add(opcoes);
            return Cancelar
                ? Task.FromException<string>(new PasskeyNaoUsadaException("A passkey não foi usada. Tente de novo ou use a senha."))
                : Task.FromResult(resposta);
        }
    }

    private static HttpResponseMessage Resposta(HttpStatusCode status, string json = "") => new(status)
    {
        Content = new StringContent(json, Encoding.UTF8, json.Contains("\"type\"") ? "application/problem+json" : "application/json"),
    };

    private static readonly string Login = $$"""{"token":"{{Token}}","expiraEmUtc":"2026-12-11T00:00:00Z","profissionalId":"marina","usuario":"marina","metodo":"senha"}""";

    private static PainelApi Criar(ServidorFalso servidor, IPasskeysDoNavegador? navegador = null) =>
        new(new HttpClient(servidor) { BaseAddress = new Uri("https://api.teste/") }, navegador);

    private static async Task<PainelApi> LogadoAsync(ServidorFalso servidor, IPasskeysDoNavegador? navegador = null)
    {
        var api = Criar(servidor, navegador);
        Assert.Null(await api.EntrarAsync("marina", "senha-gerada-" + Guid.NewGuid().ToString("N")));
        return api;
    }

    [Fact]
    public async Task Token_fica_na_memoria_e_vai_no_header_authorization()
    {
        var servidor = new ServidorFalso((_, n) => n == 1 ? Resposta(HttpStatusCode.OK, Login) : Resposta(HttpStatusCode.OK, "[]"));
        var api = await LogadoAsync(servidor);

        Assert.Equal(Token, api.Acesso!.Token);
        Assert.Equal("senha", api.Acesso.Metodo);
        await api.ListarAsync();
        Assert.Equal($"Bearer {Token}", servidor.Pedidos[^1].Autorizacao);
    }

    [Fact]
    public async Task Pedido_de_reautenticacao_abre_a_confirmacao_e_repete_a_acao()
    {
        var sessao = """{"protocolo":"ACL-1","status":"Cancelado","servico":"x","profissionalId":"marina","profissional":"Marina","inicio":"2026-12-14T08:00:00","fim":"2026-12-14T08:50:00","modalidade":"Presencial","nomePaciente":"P","email":"p@t.com","telefone":"1","mensagem":null}""";
        var servidor = new ServidorFalso((pedido, n) => n switch
        {
            1 => Resposta(HttpStatusCode.OK, Login),
            2 => Resposta(HttpStatusCode.Unauthorized, Reautenticacao),
            3 => Resposta(HttpStatusCode.NoContent), // /reautenticar
            _ => Resposta(HttpStatusCode.OK, sessao),
        });
        var api = await LogadoAsync(servidor);
        var confirmacoes = 0;
        api.ConfirmarIdentidade = async () =>
        {
            confirmacoes++;
            return await api.ReautenticarComSenhaAsync("senha-gerada-" + Guid.NewGuid().ToString("N")) is null;
        };

        var cancelada = await api.CancelarAsync("ACL-1");

        Assert.Equal(StatusSessao.Cancelado, cancelada.Status);
        Assert.Equal(1, confirmacoes);
        Assert.Equal(["/api/painel/login", "/api/painel/agendamentos/ACL-1/cancelar", "/api/painel/reautenticar", "/api/painel/agendamentos/ACL-1/cancelar"],
            servidor.Pedidos.Select(p => p.Url));
        Assert.True(api.Autenticado);
    }

    [Fact]
    public async Task Confirmacao_cancelada_nao_faz_a_acao_e_mantem_a_sessao()
    {
        var servidor = new ServidorFalso((_, n) => n == 1 ? Resposta(HttpStatusCode.OK, Login) : Resposta(HttpStatusCode.Unauthorized, Reautenticacao));
        var api = await LogadoAsync(servidor);
        api.ConfirmarIdentidade = () => Task.FromResult(false);

        await Assert.ThrowsAsync<ReautenticacaoCanceladaException>(() => api.DesbloquearAsync(7));

        Assert.True(api.Autenticado);
        Assert.Equal(2, servidor.Pedidos.Count); // não repetiu
    }

    [Fact]
    public async Task Sem_tela_de_confirmacao_a_acao_e_cancelada()
    {
        var servidor = new ServidorFalso((_, n) => n == 1 ? Resposta(HttpStatusCode.OK, Login) : Resposta(HttpStatusCode.Unauthorized, Reautenticacao));
        var api = await LogadoAsync(servidor);
        await Assert.ThrowsAsync<ReautenticacaoCanceladaException>(() => api.SairDeTodosAsync());
        Assert.True(api.Autenticado);
    }

    [Fact]
    public async Task Reautenticacao_pedida_de_novo_depois_de_confirmar_nao_entra_em_ciclo()
    {
        var servidor = new ServidorFalso((_, n) => n == 1 ? Resposta(HttpStatusCode.OK, Login) : Resposta(HttpStatusCode.Unauthorized, Reautenticacao));
        var api = await LogadoAsync(servidor);
        var confirmacoes = 0;
        api.ConfirmarIdentidade = () => Task.FromResult(++confirmacoes > 0);

        await Assert.ThrowsAsync<ReautenticacaoCanceladaException>(() => api.RemoverPasskeyAsync(3));
        Assert.Equal(1, confirmacoes);
    }

    [Fact]
    public async Task Sessao_vencida_sai_e_pede_para_entrar_de_novo()
    {
        var servidor = new ServidorFalso((_, n) => n == 1 ? Resposta(HttpStatusCode.OK, Login)
            : Resposta(HttpStatusCode.Unauthorized, """{"title":"Unauthorized","status":401,"detail":"Entre com sua passkey ou senha."}"""));
        var api = await LogadoAsync(servidor);
        var confirmou = false;
        api.ConfirmarIdentidade = () => Task.FromResult(confirmou = true);

        await Assert.ThrowsAsync<AcessoNegadoException>(() => api.ListarAsync());

        Assert.False(api.Autenticado);
        Assert.False(confirmou); // 401 comum não abre a confirmação
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent, null)]
    [InlineData(HttpStatusCode.BadRequest, "Senha incorreta.")]
    [InlineData(HttpStatusCode.TooManyRequests, "bloqueada")]
    public async Task Reautenticar_com_senha_traduz_a_resposta(HttpStatusCode status, string? trecho)
    {
        var servidor = new ServidorFalso((_, n) => n == 1 ? Resposta(HttpStatusCode.OK, Login)
            : Resposta(status, status == HttpStatusCode.TooManyRequests ? """{"type":"x","detail":"Entrada com senha bloqueada por 15 minutos."}""" : ""));
        var api = await LogadoAsync(servidor);

        var erro = await api.ReautenticarComSenhaAsync("senha-gerada-" + Guid.NewGuid().ToString("N"));

        if (trecho is null)
            Assert.Null(erro);
        else
            Assert.Contains(trecho, erro);
        Assert.Equal("/api/painel/reautenticar", servidor.Pedidos[^1].Url);
        Assert.Equal($"Bearer {Token}", servidor.Pedidos[^1].Autorizacao);
    }

    [Fact]
    public async Task Login_bloqueado_mostra_o_aviso_da_api()
    {
        var servidor = new ServidorFalso((_, _) => Resposta(HttpStatusCode.TooManyRequests,
            """{"type":"x","detail":"Muitas tentativas. Quem tem passkey pode entrar com ela."}"""));
        Assert.Contains("passkey", await Criar(servidor).EntrarAsync("marina", "qualquer-coisa-com-15"));
    }

    [Fact]
    public async Task Entra_com_passkey_repassando_o_desafio_ao_navegador()
    {
        var opcoes = """{"challenge":"abc","rpId":"anagreghi.github.io","userVerification":"required"}""";
        var servidor = new ServidorFalso((_, n) => n == 1
            ? Resposta(HttpStatusCode.OK, JsonSerializer.Serialize(new { id = "desafio-1", opcoes }))
            : Resposta(HttpStatusCode.OK, Login.Replace("\"senha\"", "\"passkey\"")));
        var navegador = new NavegadorFalso();
        var api = Criar(servidor, navegador);

        Assert.Null(await api.EntrarComPasskeyAsync());

        Assert.Equal(opcoes, Assert.Single(navegador.Opcoes));
        Assert.Equal(["/api/painel/passkeys/entrar/opcoes", "/api/painel/passkeys/entrar"], servidor.Pedidos.Select(p => p.Url));
        using var corpo = JsonDocument.Parse(servidor.Pedidos[1].Corpo!);
        Assert.Equal("desafio-1", corpo.RootElement.GetProperty("id").GetString());
        Assert.Equal("""{"tipo":"assinada"}""", corpo.RootElement.GetProperty("resposta").GetString());
        Assert.Equal("passkey", api.Acesso!.Metodo);
    }

    [Fact]
    public async Task Passkey_cancelada_ou_sem_configuracao_nao_entra()
    {
        var navegador = new NavegadorFalso { Cancelar = true };
        var comDesafio = new ServidorFalso((_, _) => Resposta(HttpStatusCode.OK, """{"id":"d","opcoes":"{}"}"""));
        Assert.Contains("não foi usada", await Criar(comDesafio, navegador).EntrarComPasskeyAsync());

        var semPasskeys = new ServidorFalso((_, _) => Resposta(HttpStatusCode.ServiceUnavailable, """{"type":"x","detail":"sem passkeys"}"""));
        var api = Criar(semPasskeys, new NavegadorFalso());
        Assert.Contains("usuário e senha", await api.EntrarComPasskeyAsync());
        Assert.False(api.Autenticado);
    }

    [Fact]
    public async Task Cadastra_passkey_com_o_desafio_da_api()
    {
        var servidor = new ServidorFalso((_, n) => n switch
        {
            1 => Resposta(HttpStatusCode.OK, Login),
            2 => Resposta(HttpStatusCode.OK, """{"id":"desafio-2","opcoes":"{\"rp\":{\"id\":\"anagreghi.github.io\"}}"}"""),
            _ => Resposta(HttpStatusCode.Created, """{"id":5,"nome":"celular","criadaEmUtc":"2026-12-10T12:00:00Z","usadaEmUtc":null,"sincronizada":true}"""),
        });
        var navegador = new NavegadorFalso();
        var api = await LogadoAsync(servidor, navegador);

        var criada = await api.CadastrarPasskeyAsync("celular");

        Assert.Equal((5, "celular"), (criada.Id, criada.Nome));
        Assert.Equal("""{"rp":{"id":"anagreghi.github.io"}}""", Assert.Single(navegador.Opcoes));
        using var corpo = JsonDocument.Parse(servidor.Pedidos[^1].Corpo!);
        Assert.Equal("desafio-2", corpo.RootElement.GetProperty("id").GetString());
        Assert.Equal("celular", corpo.RootElement.GetProperty("nome").GetString());
    }

    [Fact]
    public async Task Sair_avisa_a_api_e_esquece_o_token_mesmo_sem_resposta()
    {
        var servidor = new ServidorFalso((_, n) => n == 1 ? Resposta(HttpStatusCode.OK, Login) : throw new HttpRequestException("sem rede"));
        var api = await LogadoAsync(servidor);

        await api.SairAsync();

        Assert.False(api.Autenticado);
        Assert.Equal(("/api/painel/sair", $"Bearer {Token}"), (servidor.Pedidos[^1].Url, servidor.Pedidos[^1].Autorizacao));
    }

    [Fact]
    public async Task Sair_de_todos_esquece_o_token()
    {
        var servidor = new ServidorFalso((_, n) => n == 1 ? Resposta(HttpStatusCode.OK, Login) : Resposta(HttpStatusCode.NoContent));
        var api = await LogadoAsync(servidor);
        await api.SairDeTodosAsync();
        Assert.False(api.Autenticado);
        Assert.Equal("/api/painel/sair-de-todos", servidor.Pedidos[^1].Url);
    }

    [Fact]
    public void Codigo_do_site_nao_guarda_token_no_armazenamento_do_navegador()
    {
        var fonte = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "ClinicaPsicologia"));
        var arquivos = Directory.EnumerateFiles(fonte, "*.*", SearchOption.AllDirectories)
            .Where(a => a.EndsWith(".cs") || a.EndsWith(".razor") || a.EndsWith(".js"))
            .Where(a => !a.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                        && !a.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .ToList();
        Assert.NotEmpty(arquivos);
        foreach (var arquivo in arquivos)
        {
            var texto = File.ReadAllText(arquivo);
            // uso de verdade (localStorage.setItem, "localStorage.getItem" via JS interop...), não menção em comentário
            Assert.False(texto.Contains("localStorage.", StringComparison.OrdinalIgnoreCase), $"localStorage em {arquivo}");
            Assert.False(texto.Contains("sessionStorage.", StringComparison.OrdinalIgnoreCase), $"sessionStorage em {arquivo}");
            Assert.False(texto.Contains("document.cookie", StringComparison.OrdinalIgnoreCase), $"cookie em {arquivo}");
        }
    }
}
