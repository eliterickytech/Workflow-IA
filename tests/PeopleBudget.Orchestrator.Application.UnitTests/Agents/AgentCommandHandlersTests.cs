using PeopleBudget.Orchestrator.Application.Commands.Agents;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
// Alias de tipo pro aggregate: evita colisao entre o segmento de namespace
// "Agent" e o TIPO Agent (CS0118). Nao importamos o namespace do aggregate.
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Agents;

// Cobre os handlers de Commands/Agents: happy path (persistencia + DTO),
// ramos condicionais (defaults vs. valores explicitos) e guardas not-found.
public class AgentCommandHandlersTests
{
  private readonly IAgentRepository _repository = Substitute.For<IAgentRepository>();

  /// <summary>Usuario padrao dos testes = Administrador Global: bypassa o gate
  /// de bloco compartilhado (RIC-97) e enxerga todos os blocos no DTO. Casos de
  /// negacao ficam em AgentBlockPolicyTests.</summary>
  private readonly PeopleBudget.Orchestrator.Application.Interfaces.ICurrentUserService _currentUser =
    Substitute.For<PeopleBudget.Orchestrator.Application.Interfaces.ICurrentUserService>();

  public AgentCommandHandlersTests()
  {
    _currentUser.IsGlobalAdmin.Returns(true);
    _currentUser.IsProjectAdmin.Returns(true);
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(PeopleBudget.Orchestrator.Application.Models.Scoping.ProjectScope.All);
  }

  // Agente base valido para stub de leitura (GetByIdAsync).
  private static AgentAggregate NewAgent()
    => AgentAggregate.Create("Analista", "Agente de analise", Guid.NewGuid());

  private void StubFound(AgentAggregate agent)
    => _repository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>()).Returns(agent);

  private void StubMissing()
    => _repository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>()).Returns((AgentAggregate?)null);

  // ---- CreateAgentCommandHandler ----

  [Fact]
  public async Task Create_WithDefaults_PersistsAgentAndReturnsDto()
  {
    var handler = new CreateAgentCommandHandler(_repository);
    var actor = Guid.NewGuid();
    var req = new CreateAgentRequest("Analista", "Agente de analise");

    var dto = await handler.Handle(new CreateAgentCommand(req, actor), CancellationToken.None);

    await _repository.Received(1).AddAsync(Arg.Any<AgentAggregate>(), Arg.Any<CancellationToken>());
    Assert.Equal("Analista", dto.Name);
    Assert.Equal("Agente de analise", dto.Description);
    Assert.True(dto.IsActive);
    Assert.Equal(actor.ToString(), dto.CreatedBy);
  }

  // ---- UpdateAgentCommandHandler ----

  [Fact]
  public async Task Update_WhenFound_AppliesChangesAndUpdates()
  {
    var agent = NewAgent();
    StubFound(agent);
    var handler = new UpdateAgentCommandHandler(_repository, _currentUser);
    var req = new UpdateAgentRequest("NovoNome", "NovaDesc");

    var dto = await handler.Handle(
      new UpdateAgentCommand(agent.Id.Value.ToString(), req, Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("NovoNome", dto.Name);
    Assert.Equal("NovaDesc", dto.Description);
    await _repository.Received(1).UpdateAsync(agent, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Update_WhenMissing_ThrowsAgentNotFound()
  {
    StubMissing();
    var handler = new UpdateAgentCommandHandler(_repository, _currentUser);
    var req = new UpdateAgentRequest("N", "D");

    await Assert.ThrowsAsync<AgentNotFoundException>(
      () => handler.Handle(new UpdateAgentCommand(Guid.NewGuid().ToString(), req, Guid.NewGuid()), CancellationToken.None));
  }

  // ---- DeactivateAgentCommandHandler ----

  [Fact]
  public async Task Deactivate_WhenFound_DeactivatesAndUpdates()
  {
    var agent = NewAgent();
    StubFound(agent);
    var handler = new DeactivateAgentCommandHandler(_repository, _currentUser);

    var dto = await handler.Handle(new DeactivateAgentCommand(agent.Id.Value.ToString()), CancellationToken.None);

    Assert.False(dto.IsActive);
    await _repository.Received(1).UpdateAsync(agent, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Deactivate_WhenMissing_ThrowsAgentNotFound()
  {
    StubMissing();
    var handler = new DeactivateAgentCommandHandler(_repository, _currentUser);

    await Assert.ThrowsAsync<AgentNotFoundException>(
      () => handler.Handle(new DeactivateAgentCommand(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---- AssignSkillCommandHandler ----

  [Fact]
  public async Task AssignSkill_WhenFound_AddsSkillAndUpdates()
  {
    var agent = NewAgent();
    StubFound(agent);
    var handler = new AssignSkillCommandHandler(_repository, _currentUser);
    var skillId = Guid.NewGuid();
    var req = new AssignSkillRequest(skillId.ToString());

    var dto = await handler.Handle(new AssignSkillCommand(agent.Id.Value.ToString(), req), CancellationToken.None);

    var skill = Assert.Single(dto.Skills);
    Assert.Equal(skillId.ToString(), skill.SkillId);
    Assert.True(skill.IsActive);
    await _repository.Received(1).UpdateAsync(agent, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task AssignSkill_WhenMissing_ThrowsAgentNotFound()
  {
    StubMissing();
    var handler = new AssignSkillCommandHandler(_repository, _currentUser);
    var req = new AssignSkillRequest(Guid.NewGuid().ToString());

    await Assert.ThrowsAsync<AgentNotFoundException>(
      () => handler.Handle(new AssignSkillCommand(Guid.NewGuid().ToString(), req), CancellationToken.None));
  }

  // ---- AddInstructionCommandHandler ----

  [Fact]
  public async Task AddInstruction_WhenFound_AddsInstructionAndUpdates()
  {
    var agent = NewAgent();
    StubFound(agent);
    var handler = new AddInstructionCommandHandler(_repository, _currentUser);
    var req = new AddInstructionRequest("System", "Seja conciso", 1);

    var dto = await handler.Handle(new AddInstructionCommand(agent.Id.Value.ToString(), req), CancellationToken.None);

    var instruction = Assert.Single(dto.Instructions);
    Assert.Equal("System", instruction.Category);
    Assert.Equal("Seja conciso", instruction.Content);
    Assert.Equal(1, instruction.Order);
    await _repository.Received(1).UpdateAsync(agent, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task AddInstruction_WhenMissing_ThrowsAgentNotFound()
  {
    StubMissing();
    var handler = new AddInstructionCommandHandler(_repository, _currentUser);
    var req = new AddInstructionRequest("System", "conteudo", 0);

    await Assert.ThrowsAsync<AgentNotFoundException>(
      () => handler.Handle(new AddInstructionCommand(Guid.NewGuid().ToString(), req), CancellationToken.None));
  }

  // ---- AssignToolToAgentCommandHandler ----

  [Fact]
  public async Task AssignTool_WhenFound_AddsToolAndUpdates()
  {
    var agent = NewAgent();
    StubFound(agent);
    var handler = new AssignToolToAgentCommandHandler(_repository, _currentUser);
    var toolId = Guid.NewGuid();
    var req = new AssignToolToAgentRequest(toolId.ToString());

    var dto = await handler.Handle(new AssignToolToAgentCommand(agent.Id.Value.ToString(), req), CancellationToken.None);

    Assert.NotNull(dto.Tools);
    var tool = Assert.Single(dto.Tools!);
    Assert.Equal(toolId.ToString(), tool.ToolId);
    await _repository.Received(1).UpdateAsync(agent, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task AssignTool_WhenMissing_ThrowsDomainException()
  {
    StubMissing();
    var handler = new AssignToolToAgentCommandHandler(_repository, _currentUser);
    var req = new AssignToolToAgentRequest("search_designs");

    // Load() lanca DomainException (nao a AgentNotFoundException derivada).
    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new AssignToolToAgentCommand(Guid.NewGuid().ToString(), req), CancellationToken.None));
  }

  // ---- RemoveAgentToolCommandHandler ----

  [Fact]
  public async Task RemoveTool_WhenFound_RemovesToolAndUpdates()
  {
    var agent = NewAgent();
    var tool = agent.AssignTool(ToolId.CreateNew());
    StubFound(agent);
    var handler = new RemoveAgentToolCommandHandler(_repository, _currentUser);

    var dto = await handler.Handle(
      new RemoveAgentToolCommand(agent.Id.Value.ToString(), tool.Id.Value.ToString()), CancellationToken.None);

    Assert.Empty(dto.Tools!);
    await _repository.Received(1).UpdateAsync(agent, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task RemoveTool_WhenAgentMissing_ThrowsDomainException()
  {
    StubMissing();
    var handler = new RemoveAgentToolCommandHandler(_repository, _currentUser);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(
        new RemoveAgentToolCommand(Guid.NewGuid().ToString(), Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---- RemoveAgentInstructionCommandHandler ----

  [Fact]
  public async Task RemoveInstruction_WhenFound_RemovesAndUpdates()
  {
    var agent = NewAgent();
    agent.AddInstruction("System", "Seja conciso", 1);
    var instructionId = agent.Instructions.First().Id;
    StubFound(agent);
    var handler = new RemoveAgentInstructionCommandHandler(_repository, _currentUser);

    var dto = await handler.Handle(
      new RemoveAgentInstructionCommand(agent.Id.Value.ToString(), instructionId.Value.ToString()), CancellationToken.None);

    Assert.Empty(dto.Instructions);
    await _repository.Received(1).UpdateAsync(agent, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task RemoveInstruction_WhenAgentMissing_ThrowsDomainException()
  {
    StubMissing();
    var handler = new RemoveAgentInstructionCommandHandler(_repository, _currentUser);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(
        new RemoveAgentInstructionCommand(Guid.NewGuid().ToString(), Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---- RemoveAgentSkillCommandHandler ----

  [Fact]
  public async Task RemoveSkill_WhenFound_RemovesAndUpdates()
  {
    var agent = NewAgent();
    agent.AssignSkill(new SkillId(Guid.NewGuid()));
    var agentSkillId = agent.Skills.First().Id;
    StubFound(agent);
    var handler = new RemoveAgentSkillCommandHandler(_repository, _currentUser);

    var dto = await handler.Handle(
      new RemoveAgentSkillCommand(agent.Id.Value.ToString(), agentSkillId.Value.ToString()), CancellationToken.None);

    Assert.Empty(dto.Skills);
    await _repository.Received(1).UpdateAsync(agent, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task RemoveSkill_WhenAgentMissing_ThrowsDomainException()
  {
    StubMissing();
    var handler = new RemoveAgentSkillCommandHandler(_repository, _currentUser);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(
        new RemoveAgentSkillCommand(Guid.NewGuid().ToString(), Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---- ReplaceAgentOutputsCommandHandler (RIC-73) ----

  [Fact]
  public async Task ReplaceOutputs_WhenFound_ReplacesAndUpdates()
  {
    var agent = NewAgent();
    StubFound(agent);
    var handler = new ReplaceAgentOutputsCommandHandler(_repository, _currentUser);
    var req = new ReplaceAgentOutputsRequest(new List<AgentOutputDto>
    {
      new("spec.md", "documentation", true, "Especificacao"),
      new("plan.md", "documentation", false, "Plano"),
    });

    var dto = await handler.Handle(
      new ReplaceAgentOutputsCommand(agent.Id.Value.ToString(), req, Guid.NewGuid()), CancellationToken.None);

    Assert.NotNull(dto.Outputs);
    Assert.Equal(2, dto.Outputs!.Count);
    Assert.Contains(dto.Outputs, o => o.Name == "spec.md" && o.Required);
    Assert.Contains(dto.Outputs, o => o.Name == "plan.md" && !o.Required);
    await _repository.Received(1).UpdateAsync(agent, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ReplaceOutputs_WithNullList_ClearsOutputs()
  {
    var agent = NewAgent();
    agent.ReplaceOutputs(new[] { new PeopleBudget.Orchestrator.Domain.Aggregates.Agent.AgentOutput("x.md", "documentation", true, "d") }, Guid.NewGuid());
    StubFound(agent);
    var handler = new ReplaceAgentOutputsCommandHandler(_repository, _currentUser);
    var req = new ReplaceAgentOutputsRequest(null!);

    var dto = await handler.Handle(
      new ReplaceAgentOutputsCommand(agent.Id.Value.ToString(), req, Guid.NewGuid()), CancellationToken.None);

    Assert.NotNull(dto.Outputs);
    Assert.Empty(dto.Outputs!);
  }

  [Fact]
  public async Task ReplaceOutputs_WhenMissing_ThrowsAgentNotFound()
  {
    StubMissing();
    var handler = new ReplaceAgentOutputsCommandHandler(_repository, _currentUser);
    var req = new ReplaceAgentOutputsRequest(new List<AgentOutputDto>());

    await Assert.ThrowsAsync<AgentNotFoundException>(
      () => handler.Handle(new ReplaceAgentOutputsCommand(Guid.NewGuid().ToString(), req, Guid.NewGuid()), CancellationToken.None));
  }

  // ---- ReplaceAgentKnowledgeScopesCommandHandler (RIC-73) ----

  [Fact]
  public async Task ReplaceKnowledgeScopes_WhenFound_ReplacesAndDedups()
  {
    var agent = NewAgent();
    StubFound(agent);
    var handler = new ReplaceAgentKnowledgeScopesCommandHandler(_repository, _currentUser);
    var req = new ReplaceAgentKnowledgeScopesRequest(new List<string> { "business_rules", "BUSINESS_RULES", " activity_outputs " });

    var dto = await handler.Handle(
      new ReplaceAgentKnowledgeScopesCommand(agent.Id.Value.ToString(), req, Guid.NewGuid()), CancellationToken.None);

    Assert.NotNull(dto.KnowledgeScopes);
    Assert.Equal(new[] { "business_rules", "activity_outputs" }, dto.KnowledgeScopes);
    await _repository.Received(1).UpdateAsync(agent, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ReplaceKnowledgeScopes_WhenMissing_ThrowsAgentNotFound()
  {
    StubMissing();
    var handler = new ReplaceAgentKnowledgeScopesCommandHandler(_repository, _currentUser);
    var req = new ReplaceAgentKnowledgeScopesRequest(new List<string>());

    await Assert.ThrowsAsync<AgentNotFoundException>(
      () => handler.Handle(new ReplaceAgentKnowledgeScopesCommand(Guid.NewGuid().ToString(), req, Guid.NewGuid()), CancellationToken.None));
  }
}
