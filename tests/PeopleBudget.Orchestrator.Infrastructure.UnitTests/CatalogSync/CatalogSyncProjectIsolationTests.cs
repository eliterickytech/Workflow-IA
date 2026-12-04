using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.Catalog;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using CatalogFileAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.CatalogFile.CatalogFile;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

/// <summary>
/// Isolamento por projeto na sincronizacao: quem trabalha em um produto so lista e
/// sincroniza os arquivos DAQUELE produto, mais os compartilhados.
///
/// <para>O mecanismo ja existia (<c>CatalogSyncScope.AccessibleProjectIds</c> +
/// <c>AllowsProject</c>), mas <c>null</c> significa "todos" e so o controller da API
/// preenchia o campo. Todos os demais caminhos — Sincronizacao do Ambiente, criacao e
/// disparo de atividade, CLI — construiam o escopo sem recorte e varriam
/// <c>.ai/&lt;todos-os-slugs&gt;/</c>. Nao era so ruido de listagem: item de outro projeto
/// sem par no disco e classificado como orfao candidato a remocao.</para>
/// </summary>
[Collection("mongo")]
public class CatalogSyncProjectIsolationTests
{
  private const string OwnSlug = "hr-peoplebudget";
  private const string OtherSlug = "taf";

  private readonly MongoFixture _fixture;
  private readonly MongoCatalogFileRepository _files;
  private readonly MongoCatalogFamilyRepository _families;
  private readonly MongoProjectRepository _projects;
  private readonly CanonicalContentHasher _hasher = new();

  public CatalogSyncProjectIsolationTests(MongoFixture fixture)
  {
    _fixture = fixture;
    fixture.Reset<CatalogFileAggregate>("catalog_files");
    fixture.Reset<CatalogFamily>("catalog_families");
    fixture.Reset<ProjectAggregate>("projects");
    fixture.Reset<CatalogSyncStateDocument>("catalog_sync_state");
    fixture.Reset<CatalogSyncRunDocument>("catalog_sync_runs");
    _files = new MongoCatalogFileRepository(fixture.Database);
    _families = new MongoCatalogFamilyRepository(fixture.Database);
    _projects = new MongoProjectRepository(fixture.Database);
  }

  private CatalogSyncService BuildService(string root)
  {
    var store = new MongoCatalogSyncStore(_fixture.Database);
    var family = new CatalogFilesSyncFamily(
      _files, _projects, _families, NullLogger<CatalogFilesSyncFamily>.Instance);
    var resolver = new RepoRootResolver(Options.Create(new CatalogSyncSettings { RepoRoot = root }));
    return new CatalogSyncService(resolver, _hasher, store, _families,
      new ICatalogSyncFamily[] { family }, NullLogger<CatalogSyncService>.Instance);
  }

  private static string NewRoot()
  {
    var root = Directory.CreateTempSubdirectory().FullName;
    Directory.CreateDirectory(Path.Combine(root, ".ai"));
    return root;
  }

  private static void WriteFile(string root, string relative, string content)
  {
    var abs = Path.Combine(root, ".ai", relative.Replace('/', Path.DirectorySeparatorChar));
    Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
    File.WriteAllText(abs, content);
  }

  [Fact]
  public async Task Escopo_DeUmProjeto_IgnoraAreaDeOutroProjeto_MasMantemCompartilhados()
  {
    var root = NewRoot();
    try
    {
      var own = ProjectAggregate.Create("HR PeopleBudget", OwnSlug, "projeto do usuario", Guid.NewGuid());
      var other = ProjectAggregate.Create("TAF", OtherSlug, "projeto alheio", Guid.NewGuid());
      await _projects.AddAsync(own);
      await _projects.AddAsync(other);

      WriteFile(root, "_shared/agents/developer.agent.md", "# agente compartilhado");
      WriteFile(root, "hooks/README.md", "# hooks compartilhados");
      WriteFile(root, $"{OwnSlug}/guardrails/pr.md", "# regras do meu projeto");
      WriteFile(root, $"{OtherSlug}/guardrails/pr.md", "# regras do projeto alheio");
      WriteFile(root, $"{OtherSlug}/stack/business/esocial.md", "# conteudo alheio");

      var scope = new CatalogSyncScope(Guid.NewGuid(), own.Id.Value)
      {
        AccessibleProjectIds = new[] { own.Id.Value }
      };

      await BuildService(root).RunAsync(ECatalogSyncMode.Seed, Guid.NewGuid(), scope);

      var names = (await _files.ListAsync()).Select(f => f.Name).ToHashSet();

      Assert.Contains("_shared/agents/developer.agent.md", names);
      Assert.Contains("hooks/README.md", names);
      Assert.Contains($"{OwnSlug}/guardrails/pr.md", names);

      Assert.DoesNotContain(names, n => n.StartsWith($"{OtherSlug}/", StringComparison.OrdinalIgnoreCase));
    }
    finally
    {
      Directory.Delete(root, recursive: true);
    }
  }

  [Fact]
  public async Task SemRecorte_AindaVarreTodosOsProjetos()
  {
    var root = NewRoot();
    try
    {
      var own = ProjectAggregate.Create("HR PeopleBudget", OwnSlug, "projeto do usuario", Guid.NewGuid());
      var other = ProjectAggregate.Create("TAF", OtherSlug, "projeto alheio", Guid.NewGuid());
      await _projects.AddAsync(own);
      await _projects.AddAsync(other);

      WriteFile(root, $"{OwnSlug}/guardrails/pr.md", "# meu");
      WriteFile(root, $"{OtherSlug}/guardrails/pr.md", "# alheio");

      var semRecorte = new CatalogSyncScope(Guid.NewGuid(), own.Id.Value);

      await BuildService(root).RunAsync(ECatalogSyncMode.Seed, Guid.NewGuid(), semRecorte);

      var names = (await _files.ListAsync()).Select(f => f.Name).ToHashSet();

      Assert.Contains($"{OwnSlug}/guardrails/pr.md", names);
      Assert.Contains($"{OtherSlug}/guardrails/pr.md", names);
    }
    finally
    {
      Directory.Delete(root, recursive: true);
    }
  }
}

/// <summary>
/// O recorte que a Sincronizacao do Ambiente entrega ao escopo do catalogo.
/// </summary>
public class SyncContextScopeTests
{
  private static SyncContext Build(Guid projectId)
    => new(Guid.NewGuid(), projectId, "/tmp", new HashSet<string>(), (_, _, _) => Task.CompletedTask);

  [Fact]
  public void ProjetoAtivo_VirouRecorteDeUmUnicoProjeto()
  {
    var projectId = Guid.NewGuid();

    var accessible = Build(projectId).AccessibleProjectIds;

    Assert.NotNull(accessible);
    Assert.Equal(new[] { projectId }, accessible!);
  }

  [Fact]
  public void ExecucaoDeSistema_SegueSemRecorte()
  {
    Assert.Null(Build(Guid.Empty).AccessibleProjectIds);
  }
}
