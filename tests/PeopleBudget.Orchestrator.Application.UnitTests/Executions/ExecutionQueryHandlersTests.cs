using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Queries.Executions;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using SquadAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Squad.Squad;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Executions;

// Cobre GetExecution e ListExecutions: happy path, guarda not-found e o parse
// tolerante do filtro de status (valido / invalido / ausente).
public class ExecutionQueryHandlersTests
{
  private readonly IWorkflowExecutionRepository _repo = Substitute.For<IWorkflowExecutionRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly ISquadRepository _squads = Substitute.For<ISquadRepository>();

  private static WorkflowExecution SampleExecution()
    => WorkflowExecution.Start(new WorkflowId(Guid.NewGuid()), "S", "DRH-1 - T", "c", new List<string>());

  private void StubList(IReadOnlyList<WorkflowExecution> items, int total)
  {
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.All);
    _repo.ListAsync(
        Arg.Any<EExecutionStatus?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<DateTime?>(),
        Arg.Any<DateTime?>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<Guid?>(),
        Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
      .Returns((items, total));
  }

  // ---- GetExecutionQueryHandler ----

  [Fact]
  public async Task Get_WhenFound_ReturnsDto()
  {
    var execution = SampleExecution();
    _repo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(execution);
    var handler = new GetExecutionQueryHandler(_repo);

    var dto = await handler.Handle(new GetExecutionQuery(execution.Id.ToString()), CancellationToken.None);

    Assert.Equal(execution.Id.ToString(), dto.Id);
  }

  [Fact]
  public async Task Get_WhenMissing_ThrowsDomainException()
  {
    _repo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((WorkflowExecution?)null);
    var handler = new GetExecutionQueryHandler(_repo);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new GetExecutionQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---- ListExecutionsQueryHandler ----

  [Fact]
  public async Task List_WithValidStatus_PassesParsedStatusAndMapsResults()
  {
    IReadOnlyList<WorkflowExecution> items = new List<WorkflowExecution> { SampleExecution() };
    StubList(items, 1);
    var handler = new ListExecutionsQueryHandler(_repo, _currentUser, _users, _squads);

    var result = await handler.Handle(
      new ListExecutionsQuery(Status: "running", Page: 2, PageSize: 10), CancellationToken.None);

    Assert.Single(result.Items);
    Assert.Equal(1, result.Total);
    Assert.Equal(2, result.Page);
    Assert.Equal(10, result.PageSize);
    await _repo.Received(1).ListAsync(
      Arg.Is<EExecutionStatus?>(s => s == EExecutionStatus.Running),
      Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<DateTime?>(), Arg.Any<DateTime?>(),
      2, 10, Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>());
  }

  /// <summary>A tabela ao vivo do Painel Workflow mostra quem disparou e a squad dessa
  /// pessoa: a listagem resolve os dois a partir do OwnerUserId, no vinculo do projeto da
  /// execucao, e devolve a ISSUE separada em chave e titulo.</summary>
  [Fact]
  public async Task List_ResolvesOwnerNameSquadAndIssue()
  {
    var projectId = Guid.NewGuid();
    var squad = SquadAggregate.Create("Squad Alpha", "alpha", null, Guid.NewGuid(), new ProjectId(projectId));
    var membership = UserProjectMembership.Create(
      new ProjectId(projectId), "ana@x", null, null, "Ana Souza", null, new List<SquadId> { squad.Id });
    var owner = UserAggregate.CreateWithMembership(membership);
    _users.GetByIdAsync(owner.Id, Arg.Any<CancellationToken>()).Returns(owner);
    _squads.GetByIdAsync(squad.Id, Arg.Any<CancellationToken>()).Returns(squad);

    var execution = WorkflowExecution.Start(
      new WorkflowId(Guid.NewGuid()), "S", "DRHOPERACAO-691 - [Hotfix] Titulo", "c", new List<string>(),
      ownerUserId: owner.Id.Value.ToString(), projectId: projectId);
    var anonymous = SampleExecution();
    StubList(new List<WorkflowExecution> { execution, anonymous }, 2);
    var handler = new ListExecutionsQueryHandler(_repo, _currentUser, _users, _squads);

    var result = await handler.Handle(new ListExecutionsQuery(Status: "running"), CancellationToken.None);

    var dto = result.Items.Single(i => i.Id == execution.Id.ToString());
    Assert.Equal("Ana Souza", dto.OwnerName);
    Assert.Equal("Squad Alpha", dto.OwnerSquad);
    Assert.Equal("DRHOPERACAO-691", dto.Issue);
    Assert.Equal("[Hotfix] Titulo", dto.IssueTitle);

    var other = result.Items.Single(i => i.Id == anonymous.Id.ToString());
    Assert.Null(other.OwnerName);
    Assert.Null(other.OwnerSquad);
  }

  [Fact]
  public async Task List_WithInvalidStatus_PassesNullStatus()
  {
    StubList(new List<WorkflowExecution>(), 0);
    var handler = new ListExecutionsQueryHandler(_repo, _currentUser, _users, _squads);

    var result = await handler.Handle(new ListExecutionsQuery(Status: "bogus"), CancellationToken.None);

    Assert.Empty(result.Items);
    await _repo.Received(1).ListAsync(
      Arg.Is<EExecutionStatus?>(s => s == null),
      Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<DateTime?>(), Arg.Any<DateTime?>(),
      Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task List_WithoutStatus_PassesNullStatus()
  {
    StubList(new List<WorkflowExecution>(), 0);
    var handler = new ListExecutionsQueryHandler(_repo, _currentUser, _users, _squads);

    _ = await handler.Handle(new ListExecutionsQuery(), CancellationToken.None);

    await _repo.Received(1).ListAsync(
      Arg.Is<EExecutionStatus?>(s => s == null),
      Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<DateTime?>(), Arg.Any<DateTime?>(),
      Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>());
  }
}
