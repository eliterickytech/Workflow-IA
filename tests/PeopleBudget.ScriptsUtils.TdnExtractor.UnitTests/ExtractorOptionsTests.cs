using PeopleBudget.ScriptsUtils.TdnExtractor;

namespace PeopleBudget.ScriptsUtils.TdnExtractor.UnitTests;

public class ExtractorOptionsTests
{
    private static string? Parse(string[] args, out ExtractorOptions options, Dictionary<string, string>? environment = null)
        => ExtractorOptions.TryParse(args, name => environment?.GetValueOrDefault(name), out options);

    [Fact]
    public void AceitaVariosPageIds_E_Flags()
    {
        string? error = Parse(["--page-id", "1", "2", "--output", "out", "--max-depth", "3", "--skip-download", "--throttle", "0.5"], out ExtractorOptions options);

        Assert.Null(error);
        Assert.Equal(["1", "2"], options.PageIds);
        Assert.Equal(("out", 3, true, 0.5), (options.Output, options.MaxDepth, options.SkipDownload, options.ThrottleSeconds));
    }

    [Fact]
    public void OutputEObrigatorio_PorqueDependeDoProjetoAtivo()
        => Assert.Contains("--output", Parse(["--page-id", "1"], out _));

    [Fact]
    public void PageIdEObrigatorio()
        => Assert.Contains("--page-id", Parse(["--output", "out"], out _));

    [Fact]
    public void CookieVemDoAmbiente_FlagPrevalece()
    {
        Dictionary<string, string> environment = new() { ["TDN_COOKIE"] = "do-ambiente" };

        Parse(["--page-id", "1", "--output", "o"], out ExtractorOptions fromEnvironment, environment);
        Parse(["--page-id", "1", "--output", "o", "--cookie", "da-flag"], out ExtractorOptions fromFlag, environment);

        Assert.Equal("do-ambiente", fromEnvironment.Cookie);
        Assert.Equal("da-flag", fromFlag.Cookie);
    }

    [Fact]
    public void SoConversaoNaoPedeCookie()
    {
        Parse(["--page-id", "1", "--output", "o", "--skip-extract", "--skip-download"], out ExtractorOptions options);

        Assert.False(options.NeedsCookie);
    }

    [Theory]
    [InlineData("--max-depth", "-1")]
    [InlineData("--throttle", "abc")]
    public void ValorInvalidoEhRecusado(string flag, string value)
        => Assert.NotNull(Parse(["--page-id", "1", "--output", "o", flag, value], out _));

    [Fact]
    public void ArgumentoDesconhecidoEhRecusado()
        => Assert.Contains("--foo", Parse(["--page-id", "1", "--output", "o", "--foo"], out _));

    /// <summary>
    /// A busca sobe as pastas ate achar <c>.ai/</c> e o template num projeto. A estrutura e montada
    /// aqui: <c>.ai/&lt;slug&gt;/skills/</c> e projecao da Sincronizacao do Ambiente e esta no
    /// .gitignore, entao um teste que dependesse dela falharia em todo clone limpo.
    /// </summary>
    [Fact]
    public void TemplateDaSkillEhEncontradoSubindoAPartirDaPastaAtual()
    {
        string root = Directory.CreateTempSubdirectory("tdn-template-").FullName;
        try
        {
            string template = Path.Combine(root, ".ai", "projeto-x", SkillFiles.TemplateRelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(template)!);
            File.WriteAllText(template, "# {conteudo}");
            string start = Directory.CreateDirectory(Path.Combine(root, "src", "modulo")).FullName;

            Assert.Equal(template, SkillFiles.FindTemplate(start));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void SemTemplateMaterializado_DevolveNulo()
    {
        string root = Directory.CreateTempSubdirectory("tdn-template-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, ".ai", "projeto-x", "skills"));

            Assert.Null(SkillFiles.FindTemplate(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>O template de verdade vive no banco, como anexo da skill, e a carga dele esta
    /// versionada nas migrations. E esse que precisa ter o marcador que o conversor substitui.</summary>
    [Fact]
    public void TemplateDaCargaInicial_TemOMarcadorDeConteudo()
    {
        DirectoryInfo? repository = new(AppContext.BaseDirectory);
        while (repository is not null && !File.Exists(Path.Combine(repository.FullName, "PeopleBudget.Orchestrator.sln")))
        {
            repository = repository.Parent;
        }

        Assert.NotNull(repository);
        string seed = Path.Combine(repository!.FullName, "src", "backend", "PeopleBudget.Orchestrator.Migrations",
            "Seed", "skill-attachments", "tdn-business-rules-extractor", "template.md");
        Assert.Contains("{conteudo}", File.ReadAllText(seed));
    }
}
