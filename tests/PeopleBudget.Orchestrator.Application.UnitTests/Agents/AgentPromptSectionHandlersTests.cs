using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Commands.Agents;
using PeopleBudget.Orchestrator.Application.Queries.Agents;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptForm;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Agents;

/// <summary>RIC-213: edicao por secao da instrucao do agente no Portal. Cobre a
/// query das secoes, o preview renderizado e o command que grava UMA secao —
/// incluindo os casos em que o agente ainda nao adotou uma forma, que a tela
/// precisa distinguir de "adotou mas esta vazio".</summary>
public class AgentPromptSectionHandlersTests
{
  private readonly IAgentRepository _repository = Substitute.For<IAgentRepository>();
  private readonly IPromptFormRepository _promptForms = Substitute.For<IPromptFormRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  /// <summary>Usuario padrao = Administrador Global: passa pelo gate de bloco
  /// compartilhado (RIC-97). A negacao tem teste proprio.</summary>
  public AgentPromptSectionHandlersTests()
  {
    _currentUser.IsGlobalAdmin.Returns(true);
    _currentUser.IsProjectAdmin.Returns(true);
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.All);
  }

  private static PromptForm NewForm() => PromptForm.Create(
    "agent-instruction",
    "1.0.0",
    new[]
    {
      new PromptFormSection("titulo", 0, isSlot: true, "{titulo do documento}", emitHeader: false),
      new PromptFormSection("papel", 1, isSlot: true, "{quem e o agente}"),
      new PromptFormSection("objetivo", 2, isSlot: true, "{o que entrega}"),
      new PromptFormSection("ferramentas", 3, isSlot: false, "Use apenas as skills e tools injetadas."),
    });

  private static AgentAggregate NewAgent()
    => AgentAggregate.Create("Analista", "Agente de analise", Guid.NewGuid());

  private AgentAggregate StubAgentWithForm(PromptForm form, IDictionary<string, string>? data = null)
  {
    var agent = NewAgent();
    agent.AdoptPromptForm(
      form.Id,
      data ?? new Dictionary<string, string> { ["papel"] = "Sou o analista." });

    _repository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>()).Returns(agent);
    _promptForms.GetByIdAsync(form.Id, Arg.Any<CancellationToken>()).Returns(form);
    return agent;
  }

  private GetAgentPromptSectionsQueryHandler SectionsHandler()
    => new(_repository, _promptForms, _currentUser);

  private GetAgentRenderedPromptQueryHandler RenderedHandler()
    => new(_repository, _promptForms, _currentUser);

  private UpdateAgentPromptSectionCommandHandler UpdateHandler()
    => new(_repository, _promptForms, _currentUser);

  [Fact]
  public async Task GetSections_WithForm_ReturnsSectionsInOrderWithAgentContent()
  {
    var form = NewForm();
    var agent = StubAgentWithForm(form, new Dictionary<string, string>
    {
      ["papel"] = "Sou o analista.",
      ["objetivo"] = "Entregar a analise.",
    });

    var dto = await SectionsHandler().Handle(
      new GetAgentPromptSectionsQuery(agent.Id.Value.ToString()), CancellationToken.None);

    Assert.True(dto.UsesForm);
    Assert.Equal("agent-instruction", dto.FormName);
    Assert.Equal("1.0.0", dto.FormVersion);
    Assert.Equal(new[] { "titulo", "papel", "objetivo", "ferramentas" }, dto.Sections.Select(s => s.Key));
    Assert.Equal("Sou o analista.", dto.Sections.Single(s => s.Key == "papel").Content);
    Assert.Equal("{quem e o agente}", dto.Sections.Single(s => s.Key == "papel").Template);
  }

  /// <summary>Slot sem dado nao e erro: e o estado inicial de um agente recem
  /// migrado. A tela precisa da secao listada para poder preenche-la.</summary>
  [Fact]
  public async Task GetSections_SlotWithoutData_ReturnsEmptyContent()
  {
    var form = NewForm();
    var agent = StubAgentWithForm(form);

    var dto = await SectionsHandler().Handle(
      new GetAgentPromptSectionsQuery(agent.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal(string.Empty, dto.Sections.Single(s => s.Key == "objetivo").Content);
  }

  /// <summary>Secao fixa nao tem dado por agente — o texto que vale e o da forma,
  /// devolvido em Template.</summary>
  [Fact]
  public async Task GetSections_FixedSection_HasNoAgentContent()
  {
    var form = NewForm();
    var agent = StubAgentWithForm(form, new Dictionary<string, string>
    {
      ["ferramentas"] = "Dado que o renderizador IGNORA numa secao fixa.",
    });

    var dto = await SectionsHandler().Handle(
      new GetAgentPromptSectionsQuery(agent.Id.Value.ToString()), CancellationToken.None);

    var fixedSection = dto.Sections.Single(s => s.Key == "ferramentas");
    Assert.False(fixedSection.IsSlot);
    Assert.Equal(string.Empty, fixedSection.Content);
    Assert.Equal("Use apenas as skills e tools injetadas.", fixedSection.Template);
  }

  [Fact]
  public async Task GetSections_AgentWithoutForm_ReturnsUsesFormFalseAndEmptyList()
  {
    var agent = NewAgent();
    _repository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>()).Returns(agent);

    var dto = await SectionsHandler().Handle(
      new GetAgentPromptSectionsQuery(agent.Id.Value.ToString()), CancellationToken.None);

    Assert.False(dto.UsesForm);
    Assert.Empty(dto.Sections);
    Assert.Null(dto.FormId);
  }

  /// <summary>Forma referenciada que sumiu do banco cai no mesmo tratamento de
  /// "sem forma": a tela avisa em vez de quebrar.</summary>
  [Fact]
  public async Task GetSections_WhenFormMissing_ReturnsUsesFormFalse()
  {
    var agent = NewAgent();
    agent.AdoptPromptForm(PromptFormId.CreateNew(), new Dictionary<string, string>());
    _repository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>()).Returns(agent);
    _promptForms.GetByIdAsync(Arg.Any<PromptFormId>(), Arg.Any<CancellationToken>())
      .Returns((PromptForm?)null);

    var dto = await SectionsHandler().Handle(
      new GetAgentPromptSectionsQuery(agent.Id.Value.ToString()), CancellationToken.None);

    Assert.False(dto.UsesForm);
    Assert.Empty(dto.Sections);
  }

  [Fact]
  public async Task GetSections_WhenAgentMissing_ThrowsAgentNotFound()
  {
    _repository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>())
      .Returns((AgentAggregate?)null);

    await Assert.ThrowsAsync<AgentNotFoundException>(() => SectionsHandler().Handle(
      new GetAgentPromptSectionsQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task GetSections_AgentOfForeignProject_ThrowsAgentNotFound()
  {
    var form = NewForm();
    var agent = StubAgentWithForm(form);
    agent.AssignProject(Guid.NewGuid(), Guid.NewGuid());
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of(new[] { Guid.NewGuid() }));

    await Assert.ThrowsAsync<AgentNotFoundException>(() => SectionsHandler().Handle(
      new GetAgentPromptSectionsQuery(agent.Id.Value.ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task GetRenderedPrompt_WithForm_ReturnsTextBuiltByTheRenderer()
  {
    var form = NewForm();
    var agent = StubAgentWithForm(form, new Dictionary<string, string>
    {
      ["titulo"] = "# Analista",
      ["papel"] = "Sou o analista.",
    });

    var dto = await RenderedHandler().Handle(
      new GetAgentRenderedPromptQuery(agent.Id.Value.ToString()), CancellationToken.None);

    Assert.True(dto.UsesForm);
    Assert.StartsWith("# Analista", dto.RenderedPrompt);
    Assert.Contains("#papel\nSou o analista.", dto.RenderedPrompt);
    Assert.Contains("Use apenas as skills e tools injetadas.", dto.RenderedPrompt);
    Assert.DoesNotContain("#objetivo", dto.RenderedPrompt);
  }

  [Fact]
  public async Task GetRenderedPrompt_AgentWithoutForm_ReturnsEmptyPreview()
  {
    var agent = NewAgent();
    _repository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>()).Returns(agent);

    var dto = await RenderedHandler().Handle(
      new GetAgentRenderedPromptQuery(agent.Id.Value.ToString()), CancellationToken.None);

    Assert.False(dto.UsesForm);
    Assert.Equal(string.Empty, dto.RenderedPrompt);
  }

  [Fact]
  public async Task UpdateSection_PersistsOnlyTheTargetSection()
  {
    var form = NewForm();
    var agent = StubAgentWithForm(form, new Dictionary<string, string>
    {
      ["papel"] = "Sou o analista.",
      ["objetivo"] = "Entregar a analise.",
    });

    var dto = await UpdateHandler().Handle(
      new UpdateAgentPromptSectionCommand(agent.Id.Value.ToString(), "papel", "Sou o novo analista."),
      CancellationToken.None);

    await _repository.Received(1).UpdateAsync(agent, Arg.Any<CancellationToken>());
    Assert.Equal("Sou o novo analista.", agent.SectionData["papel"]);
    Assert.Equal("Entregar a analise.", agent.SectionData["objetivo"]);
    Assert.Equal("Sou o novo analista.", dto.Sections.Single(s => s.Key == "papel").Content);
  }

  [Fact]
  public async Task UpdateSection_KeyIsCaseInsensitiveAndContentIsTrimmed()
  {
    var form = NewForm();
    var agent = StubAgentWithForm(form);

    await UpdateHandler().Handle(
      new UpdateAgentPromptSectionCommand(agent.Id.Value.ToString(), "OBJETIVO", "  Entregar.  "),
      CancellationToken.None);

    Assert.Equal("Entregar.", agent.SectionData["objetivo"]);
  }

  /// <summary>Conteudo vazio limpa o slot: o renderizador ja omite secao sem
  /// dado, e guardar string vazia deixaria lixo no documento.</summary>
  [Fact]
  public async Task UpdateSection_WithEmptyContent_ClearsTheSlot()
  {
    var form = NewForm();
    var agent = StubAgentWithForm(form, new Dictionary<string, string> { ["papel"] = "Sou o analista." });

    await UpdateHandler().Handle(
      new UpdateAgentPromptSectionCommand(agent.Id.Value.ToString(), "papel", "   "),
      CancellationToken.None);

    Assert.False(agent.SectionData.ContainsKey("papel"));
  }

  [Fact]
  public async Task UpdateSection_UnknownKey_ThrowsWithTheValidKeys()
  {
    var form = NewForm();
    var agent = StubAgentWithForm(form);

    var ex = await Assert.ThrowsAsync<InvalidAgentConfigurationException>(() => UpdateHandler().Handle(
      new UpdateAgentPromptSectionCommand(agent.Id.Value.ToString(), "inexistente", "x"),
      CancellationToken.None));

    Assert.Contains("inexistente", ex.Message);
    Assert.Contains("papel", ex.Message);
    await _repository.DidNotReceive().UpdateAsync(Arg.Any<AgentAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task UpdateSection_FixedSection_IsRejected()
  {
    var form = NewForm();
    var agent = StubAgentWithForm(form);

    await Assert.ThrowsAsync<InvalidAgentConfigurationException>(() => UpdateHandler().Handle(
      new UpdateAgentPromptSectionCommand(agent.Id.Value.ToString(), "ferramentas", "texto proprio"),
      CancellationToken.None));

    await _repository.DidNotReceive().UpdateAsync(Arg.Any<AgentAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task UpdateSection_AgentWithoutForm_IsRejected()
  {
    var agent = NewAgent();
    _repository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>()).Returns(agent);

    await Assert.ThrowsAsync<InvalidAgentConfigurationException>(() => UpdateHandler().Handle(
      new UpdateAgentPromptSectionCommand(agent.Id.Value.ToString(), "papel", "x"),
      CancellationToken.None));

    await _repository.DidNotReceive().UpdateAsync(Arg.Any<AgentAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task UpdateSection_WhenAgentMissing_ThrowsAgentNotFound()
  {
    _repository.GetByIdAsync(Arg.Any<AgentId>(), Arg.Any<CancellationToken>())
      .Returns((AgentAggregate?)null);

    await Assert.ThrowsAsync<AgentNotFoundException>(() => UpdateHandler().Handle(
      new UpdateAgentPromptSectionCommand(Guid.NewGuid().ToString(), "papel", "x"),
      CancellationToken.None));
  }

  /// <summary>Agente do catalogo compartilhado (ProjectId nulo) so o
  /// Administrador Global edita — mesma regra dos demais blocos (RIC-97).</summary>
  [Fact]
  public async Task UpdateSection_SharedAgent_ByNonGlobalAdmin_IsForbidden()
  {
    var form = NewForm();
    var agent = StubAgentWithForm(form);
    _currentUser.IsGlobalAdmin.Returns(false);

    await Assert.ThrowsAsync<SharedCatalogForbiddenException>(() => UpdateHandler().Handle(
      new UpdateAgentPromptSectionCommand(agent.Id.Value.ToString(), "papel", "x"),
      CancellationToken.None));

    await _repository.DidNotReceive().UpdateAsync(Arg.Any<AgentAggregate>(), Arg.Any<CancellationToken>());
  }
}
