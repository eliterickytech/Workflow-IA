using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Bootstrap;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.EnvironmentSync;

/// <summary>
/// A Sincronizacao do Ambiente regrava o <c>AGENTS.md</c> e o <c>PROJECT.md</c> a cada clique, com
/// o que esta no cadastro naquele momento. Antes ela so gravava quando o disco divergia do banco, e
/// um texto com marcador sem valor iria para o disco literal.
/// </summary>
public class BootstrapMaterializeRunnerTests
{
  private readonly ICatalogSyncFamily _family = Substitute.For<ICatalogSyncFamily>();
  private readonly IBootstrapDocumentService _bootstrap = Substitute.For<IBootstrapDocumentService>();

  private static CatalogSyncItem Item(string path, string? file, string? db) => new()
  {
    Family = BootstrapDocumentSyncFamily.FamilyName,
    Key = path,
    SourcePath = path,
    FileContent = file,
    DbContent = db,
  };

  private BootstrapMaterializeRunner Runner(params CatalogSyncItem[] items)
  {
    _family.Family.Returns(BootstrapDocumentSyncFamily.FamilyName);
    _family.ScanAsync(default!, default!, default, default).ReturnsForAnyArgs(items);
    _bootstrap.RefreshProjectAsync(default, default, default).ReturnsForAnyArgs(
      [new BootstrapDocumentDto("1", "p", "AGENTS.md", "1.0.0", "h", null, DateTime.UtcNow)]);
    return new BootstrapMaterializeRunner([_family], new CanonicalContentHasher(), _bootstrap);
  }

  private static SyncContext Context()
    => new(Guid.NewGuid(), Guid.NewGuid(), "C:/fake-root", new HashSet<string>(), (_, _, _) => Task.CompletedTask);

  [Fact]
  public async Task InspectionCountsOnlyDifferentRecordsWithoutWritingOrRendering()
  {
    var outcome = await Runner(
      Item("AGENTS.md", "igual", "igual"),
      Item("PROJECT.md", "antigo", "novo"),
      Item("missing.md", null, "conteudo")).InspectAsync(Context(), CancellationToken.None);
    Assert.Equal(2, outcome!.DriftCount);
    Assert.Equal(ESyncStatus.Pending, outcome.Status);
    await _family.DidNotReceiveWithAnyArgs().ExportAsync(default!, default!, default, default);
    await _bootstrap.DidNotReceiveWithAnyArgs().RefreshProjectAsync(default, default, default);
  }

  [Fact]
  public async Task ArquivoIgualAoBanco_EGravadoMesmoAssim()
  {
    var agents = Item("AGENTS.md", file: "# igual", db: "# igual");

    var outcome = await Runner(agents).RunAsync(Context(), CancellationToken.None);

    await _family.Received(1).ExportAsync(agents, Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    Assert.Equal(ESyncStatus.Completed, outcome.Status);
    await _bootstrap.ReceivedWithAnyArgs(1).MarkMaterializedAsync(default, default, default);
  }

  [Fact]
  public async Task SincronizacaoRemoveSomenteOsArquivosDeConfiguracaoRetirados()
  {
    var root = Directory.CreateTempSubdirectory();
    try
    {
      const string relative = ".ai/proj/PROJECT.md";
      var directory = Directory.CreateDirectory(Path.Combine(root.FullName, ".ai", "proj"));
      var projectDocument = Path.Combine(root.FullName, relative);
      var projectConfig = Path.Combine(directory.FullName, "config.json");
      var rootConfig = Path.Combine(root.FullName, ".ai", "config.json");
      var mcpConfig = Path.Combine(directory.FullName, "mcp.json");
      File.WriteAllText(projectDocument, "# Projeto");
      File.WriteAllText(projectConfig, "{}");
      File.WriteAllText(rootConfig, "{}");
      File.WriteAllText(mcpConfig, "{}");

      var context = Context() with { RepoRoot = root.FullName };
      var result = await Runner(Item(relative, "# Projeto", "# Projeto")).RunAsync(context, CancellationToken.None);

      Assert.Equal(ESyncStatus.Completed, result.Status);
      Assert.False(File.Exists(projectConfig));
      Assert.False(File.Exists(rootConfig));
      Assert.True(File.Exists(projectDocument));
      Assert.True(File.Exists(mcpConfig));
    }
    finally
    {
      root.Delete(recursive: true);
    }
  }

  [Fact]
  public async Task MarcadorSemValor_NaoEGravadoEOProcessoFalha()
  {
    var agents = Item("AGENTS.md", file: null, db: "# ok");
    var project = Item(".ai/proj/PROJECT.md", file: "# velho", db: "Workflows:\n{{WORKFLOWS}}\n{{NOVO_MARCADOR}}");

    var outcome = await Runner(agents, project).RunAsync(Context(), CancellationToken.None);

    await _family.Received(1).ExportAsync(agents, Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    await _family.DidNotReceive().ExportAsync(project, Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    Assert.Equal(ESyncStatus.Failed, outcome.Status);
    Assert.Equal(["AGENTS.md"], outcome.TargetPaths);
    Assert.Contains("{{WORKFLOWS}}", outcome.Error);
    Assert.Contains("{{NOVO_MARCADOR}}", outcome.Error);
    await _bootstrap.DidNotReceiveWithAnyArgs().MarkMaterializedAsync(default, default, default);
  }

  [Theory]
  [InlineData("texto com {chave} e {{ espaco }} e {{minusculo}}")]
  [InlineData("")]
  [InlineData(null)]
  public void TextoSemMarcadorDoModelo_NaoTemSobra(string? content)
    => Assert.Empty(BootstrapMaterializeRunner.UnresolvedPlaceholders(content));

  [Fact]
  public void MarcadorRepetido_ApareceUmaVez()
    => Assert.Equal(["{{AGENTS}}"], BootstrapMaterializeRunner.UnresolvedPlaceholders("{{AGENTS}} e {{AGENTS}}"));
}
