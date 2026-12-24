using System.Text.Json;
using System.Text.RegularExpressions;

namespace ClinicaPsicologia.Tests;

/// <summary>A CSP do site fica no index.html (o GitHub Pages não deixa configurar cabeçalhos).</summary>
public partial class SegurancaDoSiteTests
{
    private static readonly string Projeto = Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "ClinicaPsicologia"));

    private static string Ler(string caminho) => File.ReadAllText(Path.Combine(Projeto, caminho));

    private static string Csp()
    {
        var meta = Assert.Single(MetaCsp().Matches(Ler("wwwroot/index.html")));
        return meta.Groups[1].Value;
    }

    private static Dictionary<string, string[]> Diretivas() => Csp().Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(d => d.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        .ToDictionary(d => d[0], d => d[1..]);

    [Fact]
    public void Csp_estrita_sem_script_inline()
    {
        var csp = Diretivas();
        Assert.Equal(["'self'"], csp["default-src"]);
        Assert.Equal(["'self'", "'wasm-unsafe-eval'"], csp["script-src"]);
        Assert.Equal(["'self'"], csp["style-src"]);
        Assert.Equal(["'self'", "data:"], csp["img-src"]);
        Assert.Equal(["'none'"], csp["object-src"]);
        Assert.Equal(["'self'"], csp["base-uri"]);
        Assert.Equal(["'self'"], csp["form-action"]);
        Assert.DoesNotContain("'unsafe-inline'", Csp());
        Assert.DoesNotContain("'unsafe-eval'", Csp());
        Assert.DoesNotContain("*", Csp());
    }

    [Theory]
    [InlineData("wwwroot/appsettings.json")]
    [InlineData("wwwroot/appsettings.Development.json")]
    public void Connect_src_libera_a_origem_da_api_configurada(string configuracao)
    {
        using var json = JsonDocument.Parse(Ler(configuracao));
        var url = json.RootElement.GetProperty("Api").GetProperty("Url").GetString();
        Assert.False(string.IsNullOrWhiteSpace(url));
        var origem = new Uri(url!).GetLeftPart(UriPartial.Authority);

        Assert.Contains(origem, Diretivas()["connect-src"]);
        Assert.Equal("'self'", Diretivas()["connect-src"][0]);
    }

    [Fact]
    public void Index_tem_referrer_e_nenhum_script_inline_nem_importmap()
    {
        var html = Ler("wwwroot/index.html");
        Assert.Contains("<meta name=\"referrer\" content=\"no-referrer\" />", html);
        Assert.DoesNotContain("type=\"importmap\"", html);
        foreach (Match script in Script().Matches(html))
            Assert.Contains("src=", script.Value);
        // a CSP vem antes de qualquer recurso que a página carrega
        Assert.True(html.IndexOf("Content-Security-Policy", StringComparison.Ordinal) < html.IndexOf("<link", StringComparison.Ordinal));
    }

    [Fact]
    public void Componentes_nao_usam_estilo_nem_script_inline()
    {
        var arquivos = Directory.EnumerateFiles(Projeto, "*.razor", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Path.Combine(Projeto, "wwwroot"), "*.html", SearchOption.AllDirectories))
            .Where(a => !a.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                        && !a.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .ToList();
        Assert.NotEmpty(arquivos);
        foreach (var arquivo in arquivos)
        {
            var texto = File.ReadAllText(arquivo);
            Assert.False(texto.Contains(" style=", StringComparison.OrdinalIgnoreCase), $"style inline em {arquivo}");
            Assert.False(Regex.IsMatch(texto, @"<script(?![^>]*\bsrc=)[^>]*>", RegexOptions.IgnoreCase), $"script inline em {arquivo}");
            // onclick="..." do HTML; @onclick do Blazor não é script inline
            Assert.False(Regex.IsMatch(texto, @"(?<![@\w])on[a-z]+\s*=\s*"""), $"evento inline em {arquivo}");
        }
    }

    [Fact]
    public void Arquivos_js_chamados_pelo_csharp_existem()
    {
        foreach (var js in new[] { "js/site.js", "js/passkeys.js", "js/inatividade.js" })
            Assert.True(File.Exists(Path.Combine(Projeto, "wwwroot", js)), js);
        Assert.Contains("window.rolarPara", Ler("wwwroot/js/site.js"));
    }

    [GeneratedRegex("<meta http-equiv=\"Content-Security-Policy\" content=\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex MetaCsp();

    [GeneratedRegex("<script[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex Script();
}
