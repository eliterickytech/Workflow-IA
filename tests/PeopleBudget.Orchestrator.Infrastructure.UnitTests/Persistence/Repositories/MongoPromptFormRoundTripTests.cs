using PeopleBudget.Orchestrator.TestCommon;
using System.Text.Json;
using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptForm;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

/// <summary>
/// Prova de ponta a ponta da RIC-213 contra um Mongo REAL: grava os documentos
/// no formato exato em que a migration M181 os deixou no banco, le pelos
/// repositorios tipados e monta a secao de instrucoes pelo caminho de producao.
///
/// O golden puro exercita so o renderizador. Aqui entram as pecas que quebram
/// de verdade em runtime e nenhum teste em memoria alcanca: o
/// `PromptFormIdSerializer` (binario CSharpLegacy — se divergir do que a
/// migration grava, o agente le a forma como nula e cai no caminho antigo em
/// silencio), os class maps de `PromptForm`/`PromptFormSection` (incluindo a
/// colecao privada `_sections` e o `emitHeader`) e o mapeamento dos
/// dicionario `sectionData`.
/// </summary>
[Collection("mongo")]
public class MongoPromptFormRoundTripTests
{
  private readonly MongoFixture _fixture;
  private readonly MongoPromptFormRepository _forms;
  private readonly MongoAgentRepository _agents;
  private static readonly GoldenFixture Golden = LoadGolden();

  public MongoPromptFormRoundTripTests(MongoFixture fixture)
  {
    _fixture = fixture;
    fixture.Reset<PromptForm>("prompt_forms");
    fixture.Reset<AgentAggregate>("agents");
    _forms = new MongoPromptFormRepository(fixture.Database);
    _agents = new MongoAgentRepository(fixture.Database, new NoOpDomainEventDispatcher());
  }

  public static TheoryData<string> AgentNames()
  {
    var data = new TheoryData<string>();
    foreach (var agent in Golden.Agents)
      data.Add(agent.Name);
    return data;
  }

  [Theory]
  [MemberData(nameof(AgentNames))]
  public async Task InstructionSectionFromMongoMatchesTheOriginalText(string agentName)
  {
    var snapshot = Golden.Agents.Single(agent => agent.Name == agentName);
    var formId = Guid.NewGuid();

    await SeedFormAsync(formId);
    var agentId = await SeedAgentAsync(snapshot, formId);

    var form = await _forms.GetByNameAsync("agent-instruction");
    var agent = await _agents.GetByIdAsync(new Domain.ValueObjects.AgentId(agentId));

    Assert.NotNull(form);
    Assert.NotNull(agent);
    Assert.NotNull(agent!.PromptFormId);
    Assert.Equal(formId, agent.PromptFormId!.Value);

    var section = PromptSections.BuildAgentInstructionsSection(agent, form);

    Assert.Equal(
      Normalize($"=== AGENT INSTRUCTIONS ===\n[instructions] {snapshot.Original}"),
      Normalize(section));
  }

  /// <summary>Sem o serializer no formato certo o agente leria a forma como
  /// nula e cairia no caminho antigo SEM ERRO NENHUM — o modo de falha mais
  /// caro, porque a migracao pareceria aplicada e o prompt continuaria vindo do
  /// texto velho.</summary>
  [Fact]
  public async Task PromptFormIdIsStoredAsTheSameBinaryTheMigrationWrites()
  {
    var snapshot = Golden.Agents[0];
    var formId = Guid.NewGuid();
    await SeedFormAsync(formId);
    var agentId = await SeedAgentAsync(snapshot, formId);

    var agent = await _agents.GetByIdAsync(new Domain.ValueObjects.AgentId(agentId));
    agent!.AdoptPromptForm(agent.PromptFormId!, snapshot.SectionData);
    await _agents.UpdateAsync(agent);

    var raw = await _fixture.Database
      .GetCollection<BsonDocument>("agents")
      .Find(Builders<BsonDocument>.Filter.Eq("name", snapshot.Name))
      .FirstAsync();

    Assert.Equal(BsonType.Binary, raw["promptFormId"].BsonType);
    Assert.Equal(formId, raw["promptFormId"].AsBsonBinaryData.ToGuid(GuidRepresentation.CSharpLegacy));
  }

  /// <summary>Mudar a ESTRUTURA na forma muda o prompt de todos os agentes sem
  /// escrever em nenhum documento de agente — e a razao de existir da fatia.
  /// Antes, tirar uma secao do prompt exigia reescrever 13 textos.</summary>
  [Fact]
  public async Task RemovingASectionFromTheFormChangesEveryPromptWithoutTouchingAgents()
  {
    var snapshot = Golden.Agents[0];
    var formId = Guid.NewGuid();
    await SeedFormAsync(formId);
    var agentId = await SeedAgentAsync(snapshot, formId);
    var agentIdTyped = new Domain.ValueObjects.AgentId(agentId);

    var before = PromptSections.BuildAgentInstructionsSection(
      (await _agents.GetByIdAsync(agentIdTyped))!, await _forms.GetByNameAsync("agent-instruction"));
    Assert.True(HasSectionMarker(before, "criterios"));

    var form = await _forms.GetByNameAsync("agent-instruction");
    form!.ReplaceSections(form.Sections.Where(section => section.Key != "criterios"));
    await _forms.UpdateAsync(form);

    var rawAgent = await _fixture.Database
      .GetCollection<BsonDocument>("agents")
      .Find(Builders<BsonDocument>.Filter.Eq("name", snapshot.Name))
      .FirstAsync();

    var after = PromptSections.BuildAgentInstructionsSection(
      (await _agents.GetByIdAsync(agentIdTyped))!, await _forms.GetByNameAsync("agent-instruction"));

    Assert.False(HasSectionMarker(after, "criterios"));
    Assert.True(
      rawAgent["sectionData"].AsBsonDocument.Contains("criterios"),
      "O dado do agente nao pode ter sido tocado: quem mudou foi a forma.");
  }

  /// <summary>Procura o MARCADOR da secao (linha `#chave`), nao a string solta:
  /// `#criterios` tambem aparece como prosa dentro do `#handoff`.</summary>
  private static bool HasSectionMarker(string text, string key)
    => Regex.IsMatch(text, $@"^#{Regex.Escape(key)}\s*$", RegexOptions.Multiline);

  private async Task SeedFormAsync(Guid formId)
  {
    var sections = new BsonArray(Golden.Form.Sections.Select(section => new BsonDocument
    {
      { "key", section.Key },
      { "order", section.Order },
      { "isSlot", section.IsSlot },
      { "template", section.Template },
      { "emitHeader", section.EmitHeader },
    }));

    await _fixture.Database.GetCollection<BsonDocument>("prompt_forms").InsertOneAsync(new BsonDocument
    {
      { "_id", new BsonBinaryData(formId, GuidRepresentation.CSharpLegacy) },
      { "name", Golden.Form.Name },
      { "version", Golden.Form.Version },
      { "description", "fixture" },
      { "isActive", true },
      { "sections", sections },
      { "createdAt", DateTime.UtcNow },
      { "updatedAt", DateTime.UtcNow },
    });
  }

  private async Task<Guid> SeedAgentAsync(AgentSnapshot snapshot, Guid formId)
  {
    var agentId = Guid.NewGuid();

    await _fixture.Database.GetCollection<BsonDocument>("agents").InsertOneAsync(new BsonDocument
    {
      { "_id", new BsonBinaryData(agentId, GuidRepresentation.CSharpLegacy) },
      { "name", snapshot.Name },
      { "displayName", snapshot.Name },
      { "description", "fixture" },
      { "version", "1.0.0" },
      { "isActive", true },
      { "promptFormId", new BsonBinaryData(formId, GuidRepresentation.CSharpLegacy) },
      { "sectionData", ToBson(snapshot.SectionData) },
      { "instructions", new BsonArray() },
      { "createdAt", DateTime.UtcNow },
      { "updatedAt", DateTime.UtcNow },
    });

    return agentId;
  }

  private static BsonDocument ToBson(Dictionary<string, string> source)
  {
    var document = new BsonDocument();
    foreach (var (key, value) in source)
      document[key] = value;
    return document;
  }

  private static string Normalize(string value)
    => Regex.Replace(value, @"\s+", " ").Trim();

  private static GoldenFixture LoadGolden()
  {
    var path = Path.Combine(
      RepoRoot(), "tests", "PeopleBudget.Orchestrator.Application.UnitTests",
      "Goldens", "prompt-form-golden.json");

    if (!File.Exists(path))
      throw new FileNotFoundException($"Fixture do golden da forma de prompt ausente: {path}");

    return JsonSerializer.Deserialize<GoldenFixture>(
             File.ReadAllText(path),
             new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
           ?? throw new InvalidOperationException("Fixture do golden vazio.");
  }

  private static string RepoRoot()
  {
    var current = new DirectoryInfo(AppContext.BaseDirectory);
    while (current is not null && !Directory.Exists(Path.Combine(current.FullName, ".ai")))
      current = current.Parent;

    return current?.FullName ?? AppContext.BaseDirectory;
  }

  public class GoldenFixture
  {
    public FormSnapshot Form { get; set; } = new();
    public List<AgentSnapshot> Agents { get; set; } = new();
  }

  public class FormSnapshot
  {
    public string Name { get; set; } = default!;
    public string Version { get; set; } = default!;
    public List<SectionSnapshot> Sections { get; set; } = new();
  }

  public class SectionSnapshot
  {
    public string Key { get; set; } = default!;
    public int Order { get; set; }
    public bool IsSlot { get; set; }
    public string Template { get; set; } = default!;
    public bool EmitHeader { get; set; } = true;
  }

  public class AgentSnapshot
  {
    public string Name { get; set; } = default!;
    public Dictionary<string, string> SectionData { get; set; } = new();
    public string Original { get; set; } = default!;
  }
}
