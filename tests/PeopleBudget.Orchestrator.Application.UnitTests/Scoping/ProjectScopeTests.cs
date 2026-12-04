using PeopleBudget.Orchestrator.Application.Models.Scoping;
using Xunit;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Scoping;

// Cobre a logica central de escopo por projeto (RIC-87): base = projetos acessiveis,
// narrowing validado, bypass do Administrador Global e caso negativo de nao-vazamento.
public class ProjectScopeTests
{
  private static readonly Guid P1 = Guid.NewGuid();
  private static readonly Guid P2 = Guid.NewGuid();
  private static readonly Guid Foreign = Guid.NewGuid();

  [Fact]
  public void GlobalAdmin_SemProjetoPedido_RetornaTodos()
  {
    var scope = ProjectScope.Resolve(isGlobalAdmin: true, accessibleProjectIds: Array.Empty<Guid>(), requestedProjectId: null);

    Assert.True(scope.AllProjects);
    Assert.True(scope.Allows(Foreign));
    Assert.False(scope.IsEmpty);
  }

  [Fact]
  public void GlobalAdmin_ComProjetoPedido_RestringeAoProjeto()
  {
    var scope = ProjectScope.Resolve(isGlobalAdmin: true, accessibleProjectIds: Array.Empty<Guid>(), requestedProjectId: Foreign);

    Assert.False(scope.AllProjects);
    Assert.Equal(new[] { Foreign }, scope.ProjectIds);
  }

  [Fact]
  public void NaoAdmin_SemProjetoPedido_RetornaAcessiveis()
  {
    var scope = ProjectScope.Resolve(isGlobalAdmin: false, accessibleProjectIds: new[] { P1, P2 }, requestedProjectId: null);

    Assert.False(scope.AllProjects);
    Assert.Equal(new[] { P1, P2 }, scope.ProjectIds);
    Assert.True(scope.Allows(P1));
    Assert.False(scope.Allows(Foreign));
  }

  [Fact]
  public void NaoAdmin_ProjetoPedidoAcessivel_RestringeAEle()
  {
    var scope = ProjectScope.Resolve(isGlobalAdmin: false, accessibleProjectIds: new[] { P1, P2 }, requestedProjectId: P2);

    Assert.False(scope.AllProjects);
    Assert.Equal(new[] { P2 }, scope.ProjectIds);
  }

  [Fact]
  public void NaoAdmin_ProjetoPedidoForaDoAcesso_RetornaVazio_SemVazamento()
  {
    var scope = ProjectScope.Resolve(isGlobalAdmin: false, accessibleProjectIds: new[] { P1, P2 }, requestedProjectId: Foreign);

    Assert.False(scope.AllProjects);
    Assert.True(scope.IsEmpty);
    Assert.False(scope.Allows(Foreign));
  }

  [Fact]
  public void NaoAdmin_SemAcessoNenhum_RetornaVazio()
  {
    var scope = ProjectScope.Resolve(isGlobalAdmin: false, accessibleProjectIds: Array.Empty<Guid>(), requestedProjectId: null);

    Assert.True(scope.IsEmpty);
  }
}
