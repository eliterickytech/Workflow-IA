using PeopleBudget.Orchestrator.Application.Queries.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;

namespace PeopleBudget.Orchestrator.Application.UnitTests.CatalogSync;

public class GetCatalogIntegrityReportQueryHandlerTests
{
  private readonly IAgentRepository _agents = Substitute.For<IAgentRepository>();
  private readonly ISkillRepository _skills = Substitute.For<ISkillRepository>();
  private readonly IToolRepository _tools = Substitute.For<IToolRepository>();

  private GetCatalogIntegrityReportQueryHandler NewHandler() => new(_agents, _skills, _tools);

  private void StubAgents(params AgentAggregate[] agents)
    => _agents.FindAsync(Arg.Any<ISpecification<AgentAggregate>>(), Arg.Any<CancellationToken>())
      .Returns(agents);

  [Fact]
  public async Task Handle_DanglingSkill_IsReported()
  {
    var agent = AgentAggregate.Create("Analista", "Agente", Guid.NewGuid());
    var skillId = SkillId.CreateNew();
    agent.AssignSkill(skillId);
    StubAgents(agent);
    _skills.GetByIdAsync(skillId, Arg.Any<CancellationToken>()).Returns((Skill?)null);

    var report = await NewHandler().Handle(new GetCatalogIntegrityReportQuery(), CancellationToken.None);

    Assert.Equal(1, report.AgentsChecked);
    Assert.Equal(1, report.DanglingCount);
    var dangling = Assert.Single(report.Dangling);
    Assert.Equal("skill", dangling.ReferenceKind);
    Assert.Equal(skillId.Value.ToString(), dangling.TargetId);
    Assert.Equal("Analista", dangling.SourceName);
  }

  [Fact]
  public async Task Handle_ExistingSkill_ReportsNoDangling()
  {
    var agent = AgentAggregate.Create("Analista", "Agente", Guid.NewGuid());
    var skillId = SkillId.CreateNew();
    agent.AssignSkill(skillId);
    StubAgents(agent);
    _skills.GetByIdAsync(skillId, Arg.Any<CancellationToken>())
      .Returns(Skill.Create("skill", "d", ESkillCategory.Knowledge, Guid.NewGuid()));

    var report = await NewHandler().Handle(new GetCatalogIntegrityReportQuery(), CancellationToken.None);

    Assert.Equal(0, report.DanglingCount);
    Assert.Empty(report.Dangling);
  }

  [Fact]
  public async Task Handle_DanglingSubAgent_IsReported()
  {
    var agent = AgentAggregate.Create("Orquestrador", "Agente", Guid.NewGuid());
    var subAgentId = AgentId.CreateNew();
    agent.AddSubAgent(subAgentId);
    StubAgents(agent);
    _agents.GetByIdAsync(subAgentId, Arg.Any<CancellationToken>()).Returns((AgentAggregate?)null);

    var report = await NewHandler().Handle(new GetCatalogIntegrityReportQuery(), CancellationToken.None);

    var dangling = Assert.Single(report.Dangling);
    Assert.Equal("subAgent", dangling.ReferenceKind);
    Assert.Equal(subAgentId.Value.ToString(), dangling.TargetId);
  }
}
