using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.IntegrationTests.Execution;

public class McpAgentToolProviderTests
{
  [Fact]
  public async Task AgentMcpToolCatalog_ShouldExposeOnlyActiveMcpSkills()
  {
    var request = ExecutionRequestTestFactory.Create();
    var activeSkill = Skill.Create("jira-read", "Read Jira issue", ESkillCategory.Knowledge, Guid.NewGuid());
    activeSkill.ConfigureMCP("jira", "get_issue");
    var inactiveSkill = Skill.Create("old-tool", "Inactive tool", ESkillCategory.Knowledge, Guid.NewGuid());
    inactiveSkill.ConfigureMCP("jira", "old_tool");
    inactiveSkill.Deactivate();

    request.Agent.AssignSkill(activeSkill.Id);
    request.Agent.AssignSkill(inactiveSkill.Id);

    var catalog = new AgentMcpToolCatalog(
      new InMemorySkillRepository(activeSkill, inactiveSkill),
      new RegisteredMcpServerRepository(),
      Substitute.For<PeopleBudget.Orchestrator.Application.Interfaces.Capabilities.IProjectCapabilityProfileResolver>());

    var result = await catalog.ResolveAsync(request.Agent, null);

    var tool = Assert.Single(result.Tools);
    Assert.Equal("jira_get_issue", tool.FunctionName);
    Assert.Equal("get_issue", tool.RequestedToolName);
    Assert.Equal("jira", tool.ServerName);
    Assert.Equal(["get_issue"], result.AllowedToolNames);
    Assert.Equal(["jira"], result.AllowedServers);
  }

  private sealed class InMemorySkillRepository : ISkillRepository
  {
    private readonly Dictionary<SkillId, Skill> _skills;

    public InMemorySkillRepository(params Skill[] skills)
    {
      _skills = skills.ToDictionary(skill => skill.Id);
    }

    public Task<Skill?> GetByIdAsync(SkillId id, CancellationToken ct = default)
      => Task.FromResult(_skills.TryGetValue(id, out var skill) ? skill : null);

    public Task<IReadOnlyList<Skill>> FindAsync(ISpecification<Skill> spec, CancellationToken ct = default)
      => Task.FromResult<IReadOnlyList<Skill>>(_skills.Values.Where(spec.IsSatisfiedBy).ToList());

    public Task AddAsync(Skill skill, CancellationToken ct = default)
    {
      _skills[skill.Id] = skill;
      return Task.CompletedTask;
    }

    public Task UpdateAsync(Skill skill, CancellationToken ct = default)
    {
      _skills[skill.Id] = skill;
      return Task.CompletedTask;
    }
  }

  /// <summary>Sem servidores cadastrados: o filtro por IsActive/IsEnabled nao
  /// interfere e o resolve preserva o comportamento historico das skills.</summary>
  private sealed class RegisteredMcpServerRepository : IMcpServerRepository
  {
    public Task<McpServer?> GetByNameAsync(string name, CancellationToken ct = default)
      => Task.FromResult<McpServer?>(McpServer.Create(name, "stdio", "npx", null));

    public Task<McpServer?> GetByIdAsync(McpServerId id, CancellationToken ct = default)
      => Task.FromResult<McpServer?>(null);

    public Task<IReadOnlyList<McpServer>> GetAllAsync(CancellationToken ct = default)
      => Task.FromResult<IReadOnlyList<McpServer>>(Array.Empty<McpServer>());

    public Task<IReadOnlyList<McpServer>> ListAllAsync(CancellationToken ct = default)
      => Task.FromResult<IReadOnlyList<McpServer>>(Array.Empty<McpServer>());

    public Task AddAsync(McpServer server, CancellationToken ct = default)
      => Task.CompletedTask;

    public Task UpdateAsync(McpServer server, CancellationToken ct = default)
      => Task.CompletedTask;
  }
}
