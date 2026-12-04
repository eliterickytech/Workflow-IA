using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Commands.Workflows;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Workflows;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
// Alias do aggregate: o segmento de namespace de teste e "Workflows"; evita
// qualquer colisao com o TIPO Workflow (CS0118).
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Workflows;

// Cobre Create/Update/Deactivate/Get/List de Workflow: happy path,
// steps ordenados + RequiresApproval derivado, guardas not-found e a selecao
// de specification na listagem (ativos vs tipo+contexto).
public class WorkflowHandlersTests
{
  private readonly IWorkflowRepository _repository = Substitute.For<IWorkflowRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  public WorkflowHandlersTests()
    => _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.All);

  private static WorkflowAggregate SampleWorkflow()
    => WorkflowAggregate.Create("W", "d", EWorkflowType.Simple, EWorkflowContext.General, Guid.NewGuid());

  // ---- CreateWorkflowCommandHandler ----

  [Fact]
  public async Task Create_WithoutSteps_PersistsAndReturnsDto()
  {
    var handler = new CreateWorkflowCommandHandler(_repository);
    var actor = Guid.NewGuid();
    var req = new CreateWorkflowRequest("Basico", "desc", EWorkflowType.Simple, EWorkflowContext.General, true, true, null);

    var dto = await handler.Handle(new CreateWorkflowCommand(req, actor), CancellationToken.None);

    Assert.Equal("Basico", dto.Name);
    Assert.Equal(EWorkflowType.Simple, dto.Type);
    Assert.Equal(EWorkflowContext.General, dto.Context);
    Assert.Empty(dto.Steps);
    Assert.Equal(actor.ToString(), dto.CreatedBy);
    await _repository.Received(1).AddAsync(Arg.Any<WorkflowAggregate>(), Arg.Any<CancellationToken>());
    await _repository.Received(1).AddAsync(Arg.Is<WorkflowAggregate>(w => w.HumanHandoffsRequired), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Create_WithSteps_AddsStepsOrderedAndDerivesRequiresApproval()
  {
    var handler = new CreateWorkflowCommandHandler(_repository);
    var steps = new List<CreateWorkflowStepRequest>
    {
      new(Guid.NewGuid().ToString(), "ExpertDeveloper", 2, false, 30),
      new(Guid.NewGuid().ToString(), "ProductOwner", 1, true, 45),
    };
    var req = new CreateWorkflowRequest("SDD", "desc", EWorkflowType.Middle, EWorkflowContext.Backend, false, false, steps);

    var dto = await handler.Handle(new CreateWorkflowCommand(req, Guid.NewGuid()), CancellationToken.None);

    Assert.Equal(2, dto.Steps.Count);
    // Steps saem ordenados por Order no DTO.
    Assert.Equal(1, dto.Steps[0].Order);
    Assert.Equal("ProductOwner", dto.Steps[0].AgentName);
    Assert.Equal(45, dto.Steps[0].TimeoutMinutes);
    // RequiresApproval derivado: verdadeiro porque um step exige aprovacao.
    Assert.True(dto.RequiresApproval);
  }

  [Fact]
  public async Task Create_WithEmptyStepList_AddsNoSteps()
  {
    var handler = new CreateWorkflowCommandHandler(_repository);
    var req = new CreateWorkflowRequest(
      "X", "d", EWorkflowType.Simple, EWorkflowContext.General, true, true, new List<CreateWorkflowStepRequest>());

    var dto = await handler.Handle(new CreateWorkflowCommand(req, Guid.NewGuid()), CancellationToken.None);

    Assert.Empty(dto.Steps);
  }

  // ---- UpdateWorkflowCommandHandler ----

  [Fact]
  public async Task Update_WhenFound_AppliesChangesAndUpdates()
  {
    var workflow = WorkflowAggregate.Create("Old", "OldDesc", EWorkflowType.Simple, EWorkflowContext.General, Guid.NewGuid());
    _repository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var handler = new UpdateWorkflowCommandHandler(_repository);
    var req = new UpdateWorkflowRequest("New", "NewDesc", false, false);

    var dto = await handler.Handle(
      new UpdateWorkflowCommand(workflow.Id.Value.ToString(), req), CancellationToken.None);

    Assert.Equal("New", dto.Name);
    Assert.Equal("NewDesc", dto.Description);
    Assert.False(dto.UseRAG);
    Assert.False(dto.EnableCheckpoints);
    await _repository.Received(1).UpdateAsync(workflow, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Update_WhenMissing_ThrowsWorkflowNotFound()
  {
    _repository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns((WorkflowAggregate?)null);
    var handler = new UpdateWorkflowCommandHandler(_repository);
    var req = new UpdateWorkflowRequest("N", "D", true, true);

    await Assert.ThrowsAsync<WorkflowNotFoundException>(
      () => handler.Handle(new UpdateWorkflowCommand(Guid.NewGuid().ToString(), req), CancellationToken.None));
  }

  /// <summary>
  /// O catalogo nao e texto digitado: titulo, "quando usar" e fases saem do cadastro. Renomear o
  /// workflow muda o titulo exibido, mas a chave que hooks e skills citam nao muda.
  /// </summary>
  [Fact]
  public async Task Update_Renomear_PreservaAChaveEMudaOTituloDerivado()
  {
    var workflow = WorkflowAggregate.Create("SDD - Fullstack", "D", EWorkflowType.Hard, EWorkflowContext.General, Guid.NewGuid());
    _repository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var handler = new UpdateWorkflowCommandHandler(_repository);

    await handler.Handle(new UpdateWorkflowCommand(
      workflow.Id.Value.ToString(),
      new UpdateWorkflowRequest("Nome novo", "Descricao nova", false, false)),
      CancellationToken.None);

    Assert.Equal("sdd-fullstack", workflow.CatalogKey);
    Assert.Equal("Nome novo", workflow.CatalogTitle);
    Assert.Equal("Descricao nova", workflow.CatalogUseWhen);
  }

  // ---- DeactivateWorkflowCommandHandler ----

  [Fact]
  public async Task Deactivate_WhenFound_DeactivatesAndUpdates()
  {
    var workflow = SampleWorkflow();
    _repository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var handler = new DeactivateWorkflowCommandHandler(_repository);

    var dto = await handler.Handle(
      new DeactivateWorkflowCommand(workflow.Id.Value.ToString()), CancellationToken.None);

    Assert.False(dto.IsActive);
    await _repository.Received(1).UpdateAsync(workflow, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Deactivate_WhenMissing_ThrowsWorkflowNotFound()
  {
    _repository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns((WorkflowAggregate?)null);
    var handler = new DeactivateWorkflowCommandHandler(_repository);

    await Assert.ThrowsAsync<WorkflowNotFoundException>(
      () => handler.Handle(new DeactivateWorkflowCommand(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---- GetWorkflowByIdQueryHandler ----

  [Fact]
  public async Task Get_WhenFound_ReturnsDto()
  {
    var workflow = SampleWorkflow();
    _repository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns(workflow);
    var handler = new GetWorkflowByIdQueryHandler(_repository);

    var dto = await handler.Handle(new GetWorkflowByIdQuery(workflow.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal(workflow.Id.Value.ToString(), dto.Id);
  }

  [Fact]
  public async Task Get_WhenMissing_ThrowsWorkflowNotFound()
  {
    _repository.GetByIdAsync(Arg.Any<WorkflowId>(), Arg.Any<CancellationToken>()).Returns((WorkflowAggregate?)null);
    var handler = new GetWorkflowByIdQueryHandler(_repository);

    await Assert.ThrowsAsync<WorkflowNotFoundException>(
      () => handler.Handle(new GetWorkflowByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---- ListWorkflowsQueryHandler ----

  [Fact]
  public async Task List_WithoutFilters_UsesActiveSpecification()
  {
    _repository.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowAggregate> { SampleWorkflow() });
    var handler = new ListWorkflowsQueryHandler(_repository, _currentUser);

    var result = await handler.Handle(new ListWorkflowsQuery(), CancellationToken.None);

    Assert.Single(result);
    await _repository.Received(1).FindAsync(Arg.Any<ActiveWorkflowSpecification>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task List_WithTypeAndContext_UsesTypeAndContextSpecification()
  {
    _repository.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowAggregate>());
    var handler = new ListWorkflowsQueryHandler(_repository, _currentUser);

    _ = await handler.Handle(new ListWorkflowsQuery("Simple", "Backend"), CancellationToken.None);

    await _repository.Received(1).FindAsync(Arg.Any<WorkflowByTypeAndContextSpecification>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task List_WithOnlyType_FallsBackToActiveSpecification()
  {
    _repository.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowAggregate>());
    var handler = new ListWorkflowsQueryHandler(_repository, _currentUser);

    // Sem contexto -> nao casa (hasType && hasCtx) -> spec de ativos.
    _ = await handler.Handle(new ListWorkflowsQuery(Type: "Simple"), CancellationToken.None);

    await _repository.Received(1).FindAsync(Arg.Any<ActiveWorkflowSpecification>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task List_WithInvalidFilters_FallsBackToActiveSpecification()
  {
    _repository.FindAsync(Arg.Any<ISpecification<WorkflowAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(new List<WorkflowAggregate>());
    var handler = new ListWorkflowsQueryHandler(_repository, _currentUser);

    _ = await handler.Handle(new ListWorkflowsQuery(Type: "bogus", Context: "bogus"), CancellationToken.None);

    await _repository.Received(1).FindAsync(Arg.Any<ActiveWorkflowSpecification>(), Arg.Any<CancellationToken>());
  }
}
