using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Workspace;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Workspace;

// WorkspaceResolver monta o workspace de execucao (dirs + resolucao de repo/branch).
// Cobrimos os ramos de resolucao que nao exigem User/Squad (userId nulo): sem repo,
// repo por caminho absoluto, repo por fallback e o guard de subprojeto gerenciado.
public class WorkspaceResolverTests
{
  private readonly ISubProjectRepository _subProjects = Substitute.For<ISubProjectRepository>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly ISquadRepository _squads = Substitute.For<ISquadRepository>();
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
  private readonly IConfiguration _config = Substitute.For<IConfiguration>();

  private readonly string _executionRoot;
  private readonly string _repositoriesRoot;

  private User PortalUserWithHub()
  {
    var user = User.CreateGoogle("id", "test@example.com", "Test");
    user.Projects.Single().SetSubProjectPaths([SubProjectPath.Create(null, NewTempDir(), isDefaultForAI: true)]);
    _users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
    return user;
  }

  public WorkspaceResolverTests()
  {
    _executionRoot = NewTempDir();
    _repositoriesRoot = NewTempDir();
    _config["Workspace:ExecutionRoot"].Returns(_executionRoot);
    _config["Workspace:RepositoriesRoot"].Returns(_repositoriesRoot);
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new List<SubProject>());
  }

  private static string NewTempDir()
  {
    var dir = Path.Combine(Path.GetTempPath(), "pb-infra-ut", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    return dir;
  }

  private WorkspaceResolver Sut()
    => new(_subProjects, _users, _squads, _projects, _config,
        Substitute.For<ILogger<WorkspaceResolver>>());

  /// <summary>
  /// Sem usuario e sem projeto a branch continua sendo a ISSUE (RIC-227, Frente 10). O
  /// fallback <c>orchestrator/{id}</c> saiu junto com o prefixo de squad: qualquer nome que
  /// nao seja exatamente a ISSUE e recusado pelo guardrail do proprio sistema.
  /// </summary>
  [Fact]
  public async Task ResolveAsync_WithoutUserAndNoProjects_CreatesWorkspaceAndIssueBranch()
  {
    var executionId = Guid.NewGuid();

    var info = await Sut().ResolveAsync(executionId, Array.Empty<string>(), "DRHTEST-1");

    Assert.Equal("DRHTEST-1", info.WorkingBranch);
    Assert.Equal(string.Empty, info.SourceRepositoryPath);
    Assert.Equal(string.Empty, info.RepositoryPath);
    Assert.True(Directory.Exists(info.ArtifactsPath));
    Assert.True(Directory.Exists(info.LogsPath));
  }

  /// <summary>
  /// CT18 — o squad do usuario NAO entra no nome da branch.
  ///
  /// Antes o prefixo vinha de <c>users.projects[0].squadIds[0]</c> resolvido contra a colecao
  /// <c>squads</c>: quem pertence a dois squads via o nome mudar conforme a ordem no
  /// documento. E o resultado (<c>operacoes/DRHOPERACAO-617</c>) era recusado pelo
  /// <c>branch_name_guard</c> — o sistema bloqueava o nome que ele proprio gerava.
  /// </summary>
  [Fact]
  public async Task ResolveAsync_BranchNeverCarriesSquadPrefix()
  {
    var info = await Sut().ResolveAsync(
      Guid.NewGuid(), Array.Empty<string>(), "DRHOPERACAO-617 - Padronizar nome do perfil");

    Assert.Equal("DRHOPERACAO-617", info.WorkingBranch);
    Assert.DoesNotContain("/", info.WorkingBranch);
    await _squads.DidNotReceiveWithAnyArgs().GetByIdAsync(default!, default);
  }

  [Fact]
  public async Task ResolveAsync_WithAbsoluteUnregisteredPath_RejectsItEvenWhenItExists()
  {
    var repoDir = NewTempDir();

    await Assert.ThrowsAsync<DomainException>(() => Sut().ResolveAsync(Guid.NewGuid(), new[] { repoDir }, "DRHTEST-2"));
  }

  /// <summary>RIC-227: pedir projeto e nao achar caminho local nao pode seguir em
  /// silencio — a execucao rodaria fora do repositorio de destino.</summary>
  [Fact]
  public async Task ResolveAsync_WithProjectThatHasNoLocalPath_Throws()
  {
    var ex = await Assert.ThrowsAsync<DomainException>(
      () => Sut().ResolveAsync(Guid.NewGuid(), new[] { "repo-que-nao-existe" }, "DRHTEST-9"));

    Assert.Contains("Nenhum repositorio local", ex.Message);
    Assert.Contains("Caminhos dos subprojetos", ex.Message);
  }

  /// <summary>RIC-227: a branch leva SO a chave da ISSUE — sanitizar o rotulo inteiro
  /// produzia nomes como `area/DRHOPERACAO-617---PADRONIZAR-NOME-...`.</summary>
  [Fact]
  public async Task ResolveAsync_WithoutUser_BranchDoesNotCarryActivityTitle()
  {
    var info = await Sut().ResolveAsync(
      Guid.NewGuid(), Array.Empty<string>(), "DRHTEST-4 - Titulo longo da atividade");

    Assert.DoesNotContain("TITULO", info.WorkingBranch, StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task ResolveAsync_WithGuessedDirectoryUnderRepositoriesRoot_RejectsIt()
  {
    var repoName = "meu-repo";
    Directory.CreateDirectory(Path.Combine(_repositoriesRoot, repoName));

    await Assert.ThrowsAsync<DomainException>(() => Sut().ResolveAsync(Guid.NewGuid(), new[] { repoName }, "DRHTEST-3"));
  }

  /// <summary>
  /// A ENTREGA da atividade tem endereco estavel por ISSUE (RIC-227, Frente 14).
  ///
  /// Antes ela ia para o mesmo lugar do rascunho — um diretorio efemero por execucao
  /// (<c>C:\pb-exec\{id}</c>), que nem estava cadastrado: e o default do resolvedor quando
  /// ninguem configura <c>Workspace:ExecutionRoot</c>. Cada rodada da mesma issue gravava num
  /// canto diferente e nada ficava versionado.
  /// </summary>
  [Fact]
  public async Task ResolveAsync_WithProject_PutsDeliverablesUnderDataSlugOutIssue()
  {
    var user = PortalUserWithHub();
    var project = Project.Create("HR PeopleBudget", "hr-peoplebudget", "d", Guid.NewGuid());
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);

    var info = await Sut().ResolveAsync(
      Guid.NewGuid(), Array.Empty<string>(), "DRHOPERACAO-617 - Padronizar nome",
      userId: user.Id, projectId: project.Id.Value);

    Assert.Contains(Path.Combine("data", "hr-peoplebudget", "out", "DRHOPERACAO-617"), info.DeliverablesPath);
    Assert.True(Directory.Exists(info.DeliverablesPath));
    Assert.DoesNotContain("pb-exec", info.DeliverablesPath);
  }

  /// <summary>Sem projeto resolvido, a entrega cai no workspace: gravar em lugar efemero e
  /// melhor que nao gravar — e o log explica o motivo.</summary>
  [Fact]
  public async Task ResolveAsync_WithoutProject_FallsBackToTheWorkspace()
  {
    var info = await Sut().ResolveAsync(Guid.NewGuid(), Array.Empty<string>(), "DRHTEST-7");

    Assert.Equal(info.ArtifactsPath, info.DeliverablesPath);
  }

  /// <summary>A entrega nao herda o titulo da atividade: a pasta e a ISSUE.</summary>
  [Fact]
  public async Task ResolveAsync_DeliverablesFolderIsTheIssueOnly()
  {
    var user = PortalUserWithHub();
    var project = Project.Create("HR PeopleBudget", "hr-peoplebudget", "d", Guid.NewGuid());
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);

    var info = await Sut().ResolveAsync(
      Guid.NewGuid(), Array.Empty<string>(), "DRHTEST-8 - Titulo longo que nao deve virar pasta",
      userId: user.Id, projectId: project.Id.Value);

    Assert.EndsWith("DRHTEST-8", info.DeliverablesPath);
  }

  [Fact]
  public async Task ResolveAsync_ManagedSubProjectWithoutUser_ThrowsDomainException()
  {
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns(new List<SubProject>
      {
        SubProject.Create("meu-sub", null, "desc", null, "meu-sub", Guid.NewGuid())
      });

    await Assert.ThrowsAsync<DomainException>(
      () => Sut().ResolveAsync(Guid.NewGuid(), new[] { "meu-sub" }, "DRHTEST-4"));
  }
}
