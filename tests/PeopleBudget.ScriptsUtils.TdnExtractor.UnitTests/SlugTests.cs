using PeopleBudget.ScriptsUtils.TdnExtractor;

namespace PeopleBudget.ScriptsUtils.TdnExtractor.UnitTests;

public class SlugTests
{
    [Theory]
    [InlineData("Cálculo de Férias", "calculo-de-ferias")]
    [InlineData("  --Versão 12.1--  ", "versao-12-1")]
    [InlineData("Ação/Reação & Cia", "acao-reacao-cia")]
    [InlineData("", "untitled")]
    [InlineData(null, "untitled")]
    [InlineData("***", "untitled")]
    public void From_GeraKebabCaseAscii(string? title, string expected)
        => Assert.Equal(expected, Slug.From(title));

    [Fact]
    public void From_CortaNoTamanhoMaximoSemDeixarHifenNaPonta()
        => Assert.Equal("abc", Slug.From("abc-def", 4));

    [Theory]
    [InlineData("Diagrama Fluxo.PNG", "diagrama-fluxo.png")]
    [InlineData("tela.v2.final.jpeg", "tela-v2-final.jpeg")]
    [InlineData("sem-extensao", "sem-extensao")]
    [InlineData("arquivo.tar-gz!", "arquivo.targz")]
    public void FileName_PreservaExtensaoLimpa(string title, string expected)
        => Assert.Equal(expected, Slug.FileName(title));

    [Fact]
    public void FileName_SemTituloUsaOId()
        => Assert.Equal("attachment-42.bin", Slug.FileName(null, "42"));

    [Fact]
    public void Download_E_Conversao_ConcordamNoCaminhoDaImagemDeTituloComPonto()
    {
        string downloaded = AttachmentDownloader.RelativeTarget("Versao 12.1", "Tela 1.png", "7");
        string linked = MarkdownWriter.ImagePrefix(Path.GetFullPath("out"), Path.GetFullPath(Path.Combine("out", "versao-12-1.md")), "Versao 12.1")
                        + Slug.FileName("Tela 1.png", "7");

        Assert.Equal("versao-12-1/tela-1.png", downloaded);
        Assert.Equal("assets/images/" + downloaded, linked);
    }
}
