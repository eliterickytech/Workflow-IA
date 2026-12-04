using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Queries.Activities;
using PeopleBudget.Orchestrator.Application.Queries.SpecAssistant;
using PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using Xunit;
using ActivityAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Activity.Activity;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;
using SubProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.SubProject;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Activities;

/// <summary>
/// RIC-235: a equipe e o recorte PADRAO das telas, nao mais um cadeado exclusivo do perfil
/// restrito. O que cada teste aqui protege e uma so coisa — que a query leia o escopo de
/// VISAO (<c>GetSquadViewScopeAsync</c>) e nao o de SEGURANCA
/// (<c>GetSquadScopeAsync</c>), porque so o primeiro recorta quem nao e perfil restrito.
///
/// <para>Trocar de volta um unico <c>GetSquadViewScopeAsync</c> por
/// <c>GetSquadScopeAsync</c> faz a tela correspondente voltar a mostrar o projeto inteiro
/// — em silencio, porque ambos compilam e ambos devolvem o mesmo tipo. E esse silencio que
/// estes testes quebram.</para>
/// </summary>
public class SquadViewScopeTests
{
  private readonly IActivityRepository _activities = Substitute.For<IActivityRepository>();
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
  private readonly ISubProjectRepository _subProjects = Substitute.For<ISubProjectRepository>();
  private readonly IWorkflowRepository _workflows = Substitute.For<IWorkflowRepository>();
  private readonly IWorkflowExecutionRepository _executions = Substitute.For<IWorkflowExecutionRepository>();
  private readonly ISpecRefinementRepository _refinements = Substitute.For<ISpecRefinementRepository>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly IJiraIssueReader _jira = Substitute.For<IJiraIssueReader>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  private readonly Guid _mySquad = Guid.NewGuid();

  /// <summary>Sem corte de projeto: o alvo destes testes e o corte de EQUIPE, e um
  /// <c>ProjectScope</c> nao stubado volta nulo do substitute e derruba o handler antes
  /// de chegar la.</summary>
  public SquadViewScopeTests()
    => _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.All);

  /// <summary>Escopo de visao explicito. Sem stub, o NSubstitute auto-substitui o
  /// <c>Task&lt;IReadOnlyCollection&lt;Guid&gt;?&gt;</c> por uma colecao VAZIA — que
  /// significa "nao ve nada", nao "sem corte".</summary>
  private void StubViewScope(IReadOnlyCollection<Guid>? scope)
    => _currentUser.GetSquadViewScopeAsync(Arg.Any<CancellationToken>())
      .Returns(Task.FromResult(scope));

  /// <summary>Escopo de SEGURANCA deliberadamente diferente do de visao: se a query ler o
  /// metodo errado, o valor que chega ao repositorio denuncia qual foi lido.</summary>
  private void StubSecurityScopeOnly(IReadOnlyCollection<Guid>? scope)
    => _currentUser.GetSquadScopeAsync(Arg.Any<CancellationToken>())
      .Returns(Task.FromResult(scope));

  private void StubEmptyActivityList()
  {
    _activities.ListAsync(
        Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(),
        Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyCollection<Guid>?>(),
        Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(((IReadOnlyList<ActivityAggregate>)new List<ActivityAggregate>(), 0));
    _projects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate>());
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<SubProjectAggregate>)new List<SubProjectAggregate>());
  }

  private ListActivitiesQueryHandler NewListHandler()
    => new(_activities, _projects, _subProjects, _workflows, _executions, _currentUser, _users);

  private void StubEmptyStatusCounts()
    => _activities.GetStatusCountsAsync(
        Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(),
        Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(new ActivityStatusCounts(0, 0, 0, 0, 0, 0));

  [Fact]
  public async Task List_UsesViewScope_NotSecurityScope()
  {
    StubViewScope(new[] { _mySquad });
    StubSecurityScopeOnly(null);
    StubEmptyActivityList();

    await NewListHandler().Handle(new ListActivitiesQuery(), CancellationToken.None);

    await _activities.Received(1).ListAsync(
      Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(),
      Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyCollection<Guid>?>(),
      Arg.Is<IReadOnlyCollection<Guid>?>(sq => sq != null && sq.Contains(_mySquad)),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task List_WithViewScope_DropsCreatedByFilter()
  {
    StubViewScope(new[] { _mySquad });
    StubEmptyActivityList();

    await NewListHandler().Handle(
      new ListActivitiesQuery(CreatedBy: Guid.NewGuid().ToString()), CancellationToken.None);

    await _activities.Received(1).ListAsync(
      Arg.Any<string?>(), Arg.Any<string?>(),
      Arg.Is<string?>(c => c == null),
      Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<int>(),
      Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<IReadOnlyCollection<Guid>?>(),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task List_WithoutViewScope_StaysProjectWide()
  {
    StubViewScope(null);
    StubEmptyActivityList();

    await NewListHandler().Handle(new ListActivitiesQuery(), CancellationToken.None);

    await _activities.Received(1).ListAsync(
      Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(),
      Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IReadOnlyCollection<Guid>?>(),
      Arg.Is<IReadOnlyCollection<Guid>?>(sq => sq == null),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Summary_UsesSameScopeAsList()
  {
    StubViewScope(new[] { _mySquad });
    StubEmptyStatusCounts();

    await new GetActivitiesSummaryQueryHandler(_activities, _currentUser)
      .Handle(new GetActivitiesSummaryQuery(), CancellationToken.None);

    await _activities.Received(1).GetStatusCountsAsync(
      Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(),
      Arg.Any<IReadOnlyCollection<Guid>?>(),
      Arg.Is<IReadOnlyCollection<Guid>?>(sq => sq != null && sq.Contains(_mySquad)),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Summary_WithoutViewScope_KeepsProjectWideCount()
  {
    StubViewScope(null);
    StubEmptyStatusCounts();

    await new GetActivitiesSummaryQueryHandler(_activities, _currentUser)
      .Handle(new GetActivitiesSummaryQuery(), CancellationToken.None);

    await _activities.Received(1).GetStatusCountsAsync(
      Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(),
      Arg.Any<IReadOnlyCollection<Guid>?>(),
      Arg.Is<IReadOnlyCollection<Guid>?>(sq => sq == null),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Refinements_UsesViewScope_InsteadOfAuthor()
  {
    StubViewScope(new[] { _mySquad });
    _refinements.ListByUserAsync(
        Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<Guid?>(),
        Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(new List<SpecRefinement>());

    await new ListSpecRefinementsQueryHandler(_refinements, _currentUser)
      .Handle(new ListSpecRefinementsQuery(Guid.NewGuid(), 20, null), CancellationToken.None);

    await _refinements.Received(1).ListByUserAsync(
      Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<Guid?>(),
      Arg.Is<IReadOnlyCollection<Guid>?>(sq => sq != null && sq.Contains(_mySquad)),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Refinements_WithoutViewScope_StaysPersonal()
  {
    StubViewScope(null);
    _refinements.ListByUserAsync(
        Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<Guid?>(),
        Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(new List<SpecRefinement>());

    await new ListSpecRefinementsQueryHandler(_refinements, _currentUser)
      .Handle(new ListSpecRefinementsQuery(Guid.NewGuid(), 20, null), CancellationToken.None);

    await _refinements.Received(1).ListByUserAsync(
      Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<Guid?>(),
      Arg.Is<IReadOnlyCollection<Guid>?>(sq => sq == null),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Sidebar_ExposesAuthorOfEachSession()
  {
    var authorId = Guid.NewGuid();
    StubViewScope(new[] { _mySquad });
    _refinements.ListByUserAsync(
        Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<Guid?>(),
        Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns(new List<SpecRefinement>
      {
        new() { IssueKey = "RIC-1", CreatedBy = authorId, SquadId = _mySquad },
      });
    _jira.GetSprintsAsync(Arg.Any<string>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .Returns((IReadOnlyDictionary<string, JiraIssueSprint>)new Dictionary<string, JiraIssueSprint>());

    var items = await new GetSpecSidebarQueryHandler(_refinements, _jira, _users, _currentUser)
      .Handle(new GetSpecSidebarQuery(Guid.NewGuid().ToString(), null), CancellationToken.None);

    Assert.Equal(authorId, Assert.Single(items).CreatedBy);
  }
}
