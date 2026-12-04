using PeopleBudget.ScriptsUtils.TdnExtractor;

namespace PeopleBudget.ScriptsUtils.TdnExtractor.UnitTests;

public class StorageFormatNormalizerTests
{
    [Fact]
    public void Imagem_DeAnexoViraImgComEsquemaProprio()
    {
        string html = """<ac:image ac:alt="Tela &quot;A&quot;" ac:height="250"><ri:attachment ri:filename="tela.png" /></ac:image>""";

        Assert.Equal(
            """<img src="confluence-att://tela.png" alt="Tela &quot;A&quot;" />""",
            StorageFormatNormalizer.Normalize(html));
    }

    [Fact]
    public void Imagem_SemAltUsaOTituloOuONomeDoArquivo()
    {
        Assert.Contains("alt=\"Titulo\"", StorageFormatNormalizer.Normalize("""<ac:image ac:title="Titulo"><ri:attachment ri:filename="a.png"/></ac:image>"""));
        Assert.Contains("alt=\"a.png\"", StorageFormatNormalizer.Normalize("""<ac:image><ri:attachment ri:filename="a.png"/></ac:image>"""));
    }

    [Fact]
    public void Imagem_ExternaMantemAUrl()
        => Assert.Equal(
            """<img src="https://x/y.png" alt="imagem" />""",
            StorageFormatNormalizer.Normalize("""<ac:image><ri:url ri:value="https://x/y.png" /></ac:image>"""));

    [Fact]
    public void CorpoDeMacroCode_EmCdata_ViraPreEscapado()
    {
        string html = """<ac:structured-macro ac:name="code"><ac:plain-text-body><![CDATA[if (a < b && c) { }]]></ac:plain-text-body></ac:structured-macro>""";

        Assert.Contains("<pre>if (a &lt; b &amp;&amp; c) { }</pre>", StorageFormatNormalizer.Normalize(html));
    }

    [Fact]
    public void Link_ComEspacoViraAncoraParaODisplay()
    {
        string html = """Ver <ac:link><ri:page ri:space-key="PROT" ri:content-title="Regras de Calculo" /><ac:plain-text-link-body><![CDATA[regras]]></ac:plain-text-link-body></ac:link>.""";

        Assert.Equal(
            """Ver <a href="https://tdn.totvs.com/display/PROT/Regras+de+Calculo">regras</a>.""",
            StorageFormatNormalizer.Normalize(html));
    }

    [Fact]
    public void Link_SemEspacoViraSoORotulo()
        => Assert.Equal(
            "Ver Pagina X.",
            StorageFormatNormalizer.Normalize("""Ver <ac:link><ri:page ri:content-title="Pagina X" /></ac:link>."""));

    [Fact]
    public void Include_ComAlvoNoDumpEResolvido_SemAlvoFicaIntacto()
    {
        string macro = """<ac:structured-macro ac:name="include"><ac:parameter><ri:page ri:space-key="tec" ri:content-title="AScan" /></ac:parameter></ac:structured-macro>""";
        Dictionary<string, string> includes = new() { ["tec::AScan"] = "<p>corpo</p>" };

        Assert.Equal("<p>corpo</p>", StorageFormatNormalizer.ResolveIncludes(macro, includes, "AScan"));
        Assert.Equal(macro, StorageFormatNormalizer.ResolveIncludes(macro, new Dictionary<string, string> { ["tec::Outra"] = "x" }, "AScan"));
    }
}
