using PeopleBudget.Orchestrator.TestCommon;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO do MongoAgentRepository. Colecao "agents".
[Collection("mongo")]
public class MongoAgentRepositoryTests
{
  private readonly MongoAgentRepository _repository;

  public MongoAgentRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<Agent>("agents");
    _repository = new MongoAgentRepository(fixture.Database, new NoOpDomainEventDispatcher());
  }

  private static Agent NewAgent(string name = "Architect", string role = "architect")
  {
    var agent = Agent.Create(name, "descricao", Guid.NewGuid());
    // Define provider LLM para nao cair no bug do AiModelIdSerializer (nao trata
    // null, diferente do AiProviderIdSerializer) ao serializar LlmProviderModelId.
    // Caminho realista: agentes recebem provider/modelo no Step 3 (M052/M053).
    agent.SetLlmProvider(AiProviderId.CreateNew(), AiModelId.CreateNew(), Guid.NewGuid());
    return agent;
  }

  [Fact]
  public async Task AddAsync_ThenGetById_RoundTrips()
  {
    var agent = NewAgent();

    await _repository.AddAsync(agent);
    var found = await _repository.GetByIdAsync(agent.Id);

    Assert.NotNull(found);
    Assert.Equal(agent.Id, found!.Id);
    Assert.Equal("Architect", found.Name);
  }

  [Fact]
  public async Task GetByIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByIdAsync(AgentId.CreateNew()));
  }

  [Fact]
  public async Task FindAsync_AppliesActiveSpecification()
  {
    var active = NewAgent("A", "role-a");
    var inactive = NewAgent("B", "role-b");
    inactive.Deactivate();
    await _repository.AddAsync(active);
    await _repository.AddAsync(inactive);

    var result = await _repository.FindAsync(new ActiveAgentSpecification());

    Assert.Single(result);
    Assert.Equal("A", result[0].Name);
  }

  [Fact]
  public async Task UpdateAsync_PersistsChanges()
  {
    var agent = NewAgent();
    await _repository.AddAsync(agent);

    agent.Update("Novo", "nova desc", Guid.NewGuid());
    await _repository.UpdateAsync(agent);

    var found = await _repository.GetByIdAsync(agent.Id);
    Assert.Equal("Novo", found!.Name);
    Assert.Equal("nova desc", found.Description);
  }

  // RIC-73: agente autocontido. outputs[] + knowledgeScopes[] fazem round-trip.
  [Fact]
  public async Task OutputsAndKnowledgeScopes_RoundTrip()
  {
    var agent = NewAgent();
    agent.ReplaceOutputs(
      new[]
      {
        new AgentOutput("00-business-context.md", "documentation", true, "Contexto de negocio"),
        new AgentOutput("00-acceptance-criteria.md", "documentation", false, "Criterios de aceite"),
      },
      Guid.NewGuid());
    agent.ReplaceKnowledgeScopes(new[] { "business_rules", "activity_outputs" }, Guid.NewGuid());

    await _repository.AddAsync(agent);
    var found = await _repository.GetByIdAsync(agent.Id);

    Assert.NotNull(found);
    Assert.Equal(2, found!.Outputs.Count);
    Assert.Contains(found.Outputs, o => o.Name == "00-business-context.md" && o.Required);
    Assert.Contains(found.Outputs, o => o.Name == "00-acceptance-criteria.md" && !o.Required);
    Assert.Equal(new[] { "business_rules", "activity_outputs" }, found.KnowledgeScopes);
  }

  // RIC-73: agentes antigos (sem os campos) desserializam com colecoes vazias.
  [Fact]
  public async Task OutputsAndKnowledgeScopes_WhenAbsent_DefaultToEmpty()
  {
    var agent = NewAgent();

    await _repository.AddAsync(agent);
    var found = await _repository.GetByIdAsync(agent.Id);

    Assert.NotNull(found);
    Assert.Empty(found!.Outputs);
    Assert.Empty(found.KnowledgeScopes);
  }
}
