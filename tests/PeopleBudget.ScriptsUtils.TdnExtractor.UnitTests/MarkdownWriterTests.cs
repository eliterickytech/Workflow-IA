using PeopleBudget.ScriptsUtils.TdnExtractor;

namespace PeopleBudget.ScriptsUtils.TdnExtractor.UnitTests;

public sealed class MarkdownWriterTests : IDisposable
{
    private const string Template = "# {titulo}\n**Categoria funcional:** {categoria}\n**Arquivo original:** {pasta_arquivo}\n**Fonte URL:** {url_tdn}\n**Ultima atualizacao:** {data_iso}\n\n{conteudo}\n\n- `{slug}`\n{referencias_extras}\n";

    private readonly string _output = Path.Combine(Path.GetTempPath(), "tdn-writer-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_output))
        {
            Directory.Delete(_output, recursive: true);
        }
    }

    private static TdnPage Page(string id, string title, string rootId, string body = "<p>x</p>", params (string Id, string Title)[] ancestors) => new()
    {
        Id = id,
        Title = title,
        RootId = rootId,
        BodyStorage = body,
        Ancestors = [.. ancestors.Select(ancestor => new TdnAncestor { Id = ancestor.Id, Title = ancestor.Title })],
        Version = new TdnVersion { When = "2026-05-04T10:00:00.000-03:00" },
    };

    [Fact]
    public void RaizUnica_ViraOverview_E_FilhosEspelhamAHierarquia()
    {
        Dictionary<string, string> titles = new() { ["1"] = "Folha" };

        Assert.Equal(new PageTarget("00-overview.md", "visao-geral"), MarkdownWriter.Target(Page("1", "Folha", "1"), "1", titles, singleRoot: true));
        Assert.Equal(
            new PageTarget("verbas/calculo-de-inss.md", "verbas"),
            MarkdownWriter.Target(Page("3", "Cálculo de INSS", "1", ancestors: [("0", "Espaco"), ("1", "Folha"), ("2", "Verbas")]), "1", titles, singleRoot: true));
    }

    [Fact]
    public void VariasRaizes_CadaUmaGanhaSubpasta()
    {
        Dictionary<string, string> titles = new() { ["1"] = "Folha", ["9"] = "Ponto" };

        Assert.Equal(new PageTarget("ponto/00-overview.md", "ponto"), MarkdownWriter.Target(Page("9", "Ponto", "9"), "9", titles, singleRoot: false));
        Assert.Equal(new PageTarget("folha/regra.md", "folha"), MarkdownWriter.Target(Page("5", "Regra", "1", ancestors: [("1", "Folha")]), "1", titles, singleRoot: false));
    }

    [Fact]
    public void RootOf_SemRaizGravadaUsaOAncestral()
    {
        TdnPage page = Page("5", "Regra", string.Empty, ancestors: [("0", "Espaco"), ("9", "Ponto")]);
        page.RootId = null;

        Assert.Equal("9", MarkdownWriter.RootOf(page, ["1", "9"]));
    }

    [Fact]
    public void FillTemplate_NaoReinterpretaChavesDoConteudo()
    {
        string result = MarkdownWriter.FillTemplate("{titulo}|{conteudo}|{outro}", new Dictionary<string, string>
        {
            ["titulo"] = "T",
            ["conteudo"] = "usa {titulo} literal",
        });

        Assert.Equal("T|usa {titulo} literal|{outro}", result);
    }

    [Fact]
    public void Write_GravaEnvelopeComConteudoFielEImagemLocal()
    {
        TdnDump dump = new()
        {
            RootIds = ["1"],
            Pages =
            {
                ["1"] = Page("1", "Folha", "1", "<h1>Visao</h1>"),
                ["2"] = Page("2", "Versao 12.1", "1", """<p><ac:image><ri:attachment ri:filename="Tela.png" /></ac:image></p>""", ("1", "Folha")),
            },
            Attachments = { new TdnAttachment { PageId = "2", Id = "a1", Title = "Tela.png", MediaType = "image/png" } },
        };

        int written = new MarkdownWriter(TextWriter.Null, TextWriter.Null).Write(dump, _output, Template);

        Assert.Equal(2, written);
        string child = File.ReadAllText(Path.Combine(_output, "versao-12-1.md"));
        Assert.Contains("# Versao 12.1", child);
        Assert.Contains("**Fonte URL:** https://tdn.totvs.com/pages/viewpage.action?pageId=2", child);
        Assert.Contains("**Ultima atualizacao:** 2026-05-04", child);
        Assert.Contains("![Tela.png](assets/images/versao-12-1/tela.png)", child);
        Assert.Contains("- `versao-12-1.md` (este arquivo)", child);
        Assert.Contains("# Visao", File.ReadAllText(Path.Combine(_output, "00-overview.md")));
    }

    [Fact]
    public void Write_PaginaSemCorpoGanhaAvisoEmVezDeArquivoVazio()
    {
        TdnDump dump = new() { RootIds = ["1"], Pages = { ["1"] = Page("1", "Vazia", "1", string.Empty) } };

        new MarkdownWriter(TextWriter.Null, TextWriter.Null).Write(dump, _output, Template);

        Assert.Contains("sem corpo textual extraivel", File.ReadAllText(Path.Combine(_output, "00-overview.md")));
    }
}
