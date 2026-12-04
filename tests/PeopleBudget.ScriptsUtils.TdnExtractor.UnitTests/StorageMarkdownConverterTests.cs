using PeopleBudget.ScriptsUtils.TdnExtractor;

namespace PeopleBudget.ScriptsUtils.TdnExtractor.UnitTests;

public class StorageMarkdownConverterTests
{
    private static string Convert(string html, Dictionary<string, string>? attachments = null, string prefix = "../assets/images/pagina/")
        => new StorageMarkdownConverter("https://tdn.totvs.com", attachments ?? [], prefix).Convert(StorageFormatNormalizer.Normalize(html));

    [Fact]
    public void Titulos_Paragrafos_E_Enfase()
    {
        string markdown = Convert("<h1>Titulo</h1><p>Texto <strong>forte</strong> e <em>leve</em>&nbsp;fim.</p><h2>Sub</h2>");

        Assert.Equal("# Titulo\n\nTexto **forte** e *leve* fim.\n\n## Sub", markdown);
    }

    [Fact]
    public void Listas_Aninhadas_E_Numeradas()
    {
        string markdown = Convert("<ol><li>um</li><li>dois<ul><li>a</li></ul></li><li>tres</li></ol><p>fim</p>");

        Assert.Equal("1. um\n2. dois\n  - a\n3. tres\n\nfim", markdown);
    }

    [Fact]
    public void Tabela_MantemMarcacaoDentroDaCelula()
    {
        string markdown = Convert("<table><tbody><tr><th>Campo</th><th>Regra</th></tr><tr><td><strong>RA_SALARIO</strong></td><td>maior | igual</td></tr></tbody></table>");

        Assert.Equal("| Campo | Regra |\n| --- | --- |\n| **RA_SALARIO** | maior \\| igual |", markdown);
    }

    [Fact]
    public void Tabela_CompletaLinhasCurtas()
        => Assert.Equal(
            "| a | b |\n| --- | --- |\n| c |  |",
            Convert("<table><tr><td>a</td><td>b</td></tr><tr><td>c</td></tr></table>"));

    [Fact]
    public void BlocoDeCodigo_PreservaTextoLiteral()
    {
        string markdown = Convert("""<ac:structured-macro ac:name="code"><ac:plain-text-body><![CDATA[x := a < b]]></ac:plain-text-body></ac:structured-macro>""");

        Assert.Equal("```\nx := a < b\n```", markdown);
    }

    [Fact]
    public void Imagem_DeAnexoApontaParaOArquivoLocal()
    {
        string markdown = Convert(
            """<p><ac:image ac:alt="fluxo"><ri:attachment ri:filename="Fluxo Geral.PNG" /></ac:image></p>""",
            new Dictionary<string, string> { ["Fluxo Geral.PNG"] = "fluxo-geral.png" });

        Assert.Equal("![fluxo](../assets/images/pagina/fluxo-geral.png)", markdown);
    }

    [Fact]
    public void Imagem_PorUrlDeDownloadTambemViraLocal()
        => Assert.Equal(
            "![](../assets/images/pagina/tela-1.png)",
            Convert("""<img src="/download/attachments/123/Tela%201.png?version=1" />"""));

    [Fact]
    public void Link_RelativoGanhaABaseDoTdn()
        => Assert.Equal(
            "[pagina](https://tdn.totvs.com/display/X/Y)",
            Convert("""<a href="/display/X/Y">pagina</a>"""));

    [Fact]
    public void Comentarios_E_MacrosDesconhecidasNaoVazamMarcacao()
        => Assert.Equal(
            "antes depois",
            Convert("""antes <!-- nota --><ac:structured-macro ac:name="toc" />depois"""));

    [Fact]
    public void QuebraDeLinha_E_LinhasEmBrancoColapsadas()
        => Assert.Equal(
            "a  \nb\n\nc",
            Convert("<p>a<br/>b</p><p></p><p></p><p>c</p>"));
}
