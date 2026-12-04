using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Project;

/// <summary>
/// RepoPath do SubProject nunca absoluto no dado compartilhado (RIC-109, Frente 2).
/// </summary>
public class SubProjectRepoPathTests
{
  private static SubProject Create(string? repoPath)
    => SubProject.Create("ui", null, "desc", null, repoPath, Guid.NewGuid());

  [Fact]
  public void Create_ComCaminhoAbsoluto_Lanca()
    => Assert.Throws<DomainException>(() => Create(@"C:\Projetos\hr-peoplebudget\hr-peoplebudget-ui"));

  [Fact]
  public void Create_ComCaminhoRelativo_Aceita()
  {
    var sub = Create("../hr-peoplebudget/hr-peoplebudget-ui");
    Assert.Equal("../hr-peoplebudget/hr-peoplebudget-ui", sub.RepoPath);
  }

  [Fact]
  public void Create_SemCaminho_FicaNulo()
    => Assert.Null(Create(null).RepoPath);

  [Fact]
  public void Update_ComCaminhoAbsoluto_Lanca()
  {
    var sub = Create("../hr-peoplebudget/hr-peoplebudget-ui");
    Assert.Throws<DomainException>(() =>
      sub.Update("ui", null, "desc", null, "/home/user/repo", Guid.NewGuid()));
  }

  [Fact]
  public void Create_ComEspacos_FazTrim()
    => Assert.Equal("../hr-peoplebudget/hr-peoplebudget-ui",
      Create("  ../hr-peoplebudget/hr-peoplebudget-ui  ").RepoPath);
}
