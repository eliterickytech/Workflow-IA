using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.EnvironmentSync;

/// <summary>
/// A projecao de skills em <c>.ai/&lt;slug&gt;/skills/</c> segue o banco nos dois sentidos: grava a
/// skill que o projeto enxerga e apaga a pasta da que ele nao enxerga mais. Ate aqui o runner
/// ignorava o item com arquivo e sem banco, e a skill apagada no Portal ficava no disco.
/// </summary>
public class SkillsCatalogRunnerTests
{
  private readonly ICatalogSyncFamily _family = Substitute.For<ICatalogSyncFamily>();

  private static CatalogSyncItem Item(string name, string? file, string? db) => new()
  {
    Family = SkillsCatalogSyncFamily.FamilyName,
    Key = $"proj/{name}",
    SourcePath = $".ai/proj/skills/{name}/SKILL.md",
    FileContent = file,
    DbContent = db,
  };

  private SkillsCatalogRunner Runner()
  {
    _family.Family.Returns(SkillsCatalogSyncFamily.FamilyName);
    return new SkillsCatalogRunner([_family], new CanonicalContentHasher(), NullLogger<SkillsCatalogRunner>.Instance);
  }

  private static SyncContext Context(string root)
    => new(Guid.NewGuid(), Guid.NewGuid(), root, new HashSet<string>(), (_, _, _) => Task.CompletedTask);

  [Fact]
  public async Task SkillQueSaiuDoBanco_TemAPastaRemovida()
  {
    var removida = Item("workflow-basic", file: "# velho", db: null);
    var atual = Item("jira-connector", file: "# igual", db: "# igual");
    _family.ScanAsync(default!, default!, default, default).ReturnsForAnyArgs([removida, atual]);
    _family.RemoveOrphanAsync(default!, default!, default).ReturnsForAnyArgs(true);

    var outcome = await Runner().RunAsync(Context(Directory.CreateTempSubdirectory("pb-skc-").FullName), CancellationToken.None);

    await _family.Received(1).RemoveOrphanAsync(removida, Arg.Any<string>(), Arg.Any<CancellationToken>());
    await _family.DidNotReceive().RemoveOrphanAsync(atual, Arg.Any<string>(), Arg.Any<CancellationToken>());
    Assert.Equal([atual.SourcePath], outcome.TargetPaths);
  }

  [Fact]
  public async Task SkillAindaSemArquivo_NaoERemovidaEEGravada()
  {
    var nova = Item("nova-skill", file: null, db: "# nova");
    _family.ScanAsync(default!, default!, default, default).ReturnsForAnyArgs([nova]);

    await Runner().RunAsync(Context(Directory.CreateTempSubdirectory("pb-skc-").FullName), CancellationToken.None);

    await _family.DidNotReceiveWithAnyArgs().RemoveOrphanAsync(default!, default!, default);
    await _family.Received(1).ExportAsync(nova, Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
  }
}
