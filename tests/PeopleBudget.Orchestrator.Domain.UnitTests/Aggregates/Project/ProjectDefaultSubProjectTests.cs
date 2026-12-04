using PeopleBudget.Orchestrator.Domain.Exceptions;
using SubProjectEntity = PeopleBudget.Orchestrator.Domain.Aggregates.Project.SubProject;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Project;

/// <summary>
/// RIC-218: todo projeto tem obrigatoriamente UM subprojeto padrao entre os ativos.
/// E dele que sai o caminho quando nada e escolhido — por exemplo, para localizar a
/// raiz do repositorio na maquina do usuario.
/// </summary>
public class ProjectDefaultSubProjectTests
{
  private static readonly Guid Actor = Guid.NewGuid();

  private static ProjectAggregate NewProject()
    => ProjectAggregate.Create("HR PeopleBudget", "hr-peoplebudget", "projeto de teste", Actor);

  /// <summary>RepoPath vai RELATIVO de proposito: o dominio recusa caminho absoluto
  /// de maquina, porque localizacao fisica e dado pessoal, nao compartilhado.</summary>
  private static SubProjectEntity Add(ProjectAggregate project, string name)
    => project.AddSubProject(name, null, "d", null, $"../hr-peoplebudget/{name}", Actor);

  [Fact]
  public void FirstSubProject_BecomesDefaultOnItsOwn()
  {
    var project = NewProject();

    var backend = Add(project, "backend");

    Assert.True(backend.IsDefault);
    Assert.Equal(backend.Id, project.DefaultSubProject!.Id);
  }

  [Fact]
  public void AddingMore_DoesNotStealTheDefault()
  {
    var project = NewProject();
    var backend = Add(project, "backend");
    Add(project, "frontend");

    Assert.Equal(backend.Id, project.DefaultSubProject!.Id);
    Assert.Single(project.SubProjects, s => s.IsDefault);
  }

  [Fact]
  public void SetDefault_MovesTheFlagAndKeepsExactlyOne()
  {
    var project = NewProject();
    Add(project, "backend");
    var frontend = Add(project, "frontend");

    project.SetDefaultSubProject(frontend.Id);

    Assert.Equal(frontend.Id, project.DefaultSubProject!.Id);
    Assert.Single(project.SubProjects, s => s.IsDefault);
  }

  /// <summary>Eleger um subprojeto inativo seria eleger justamente o que esta fora
  /// de uso.</summary>
  [Fact]
  public void InactiveSubProject_CannotBecomeDefault()
  {
    var project = NewProject();
    Add(project, "backend");
    var legacy = Add(project, "legacy");
    project.DeactivateSubProject(legacy.Id);

    var ex = Assert.Throws<DomainException>(() => project.SetDefaultSubProject(legacy.Id));
    Assert.Contains("inativo", ex.Message);
  }

  [Fact]
  public void DeactivatingTheDefault_PromotesAnotherActive()
  {
    var project = NewProject();
    var backend = Add(project, "backend");
    var frontend = Add(project, "frontend");

    project.DeactivateSubProject(backend.Id);

    Assert.False(backend.IsDefault);
    Assert.Equal(frontend.Id, project.DefaultSubProject!.Id);
  }

  /// <summary>A invariante e "HAVENDO subprojeto ativo, exatamente um e o padrao" —
  /// nao "sempre tem de existir um ativo". Desativar o ultimo e legitimo e deixa o
  /// projeto sem padrao, sem quebrar.</summary>
  [Fact]
  public void DeactivatingTheLastActive_LeavesNoDefault()
  {
    var project = NewProject();
    var backend = Add(project, "backend");

    project.DeactivateSubProject(backend.Id);

    Assert.False(backend.IsDefault);
    Assert.Null(project.DefaultSubProject);
  }

  [Fact]
  public void ProjectWithoutSubProjects_HasNoDefault()
  {
    var project = NewProject();

    Assert.Null(project.DefaultSubProject);
  }
}
