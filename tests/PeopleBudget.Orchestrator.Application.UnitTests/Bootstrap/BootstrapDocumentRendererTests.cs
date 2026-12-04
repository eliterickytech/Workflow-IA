using PeopleBudget.Orchestrator.Application.Interfaces.Bootstrap;
using PeopleBudget.Orchestrator.Application.Services.Bootstrap;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Bootstrap;

/// <summary>
/// O renderizador resolve os cinco marcadores do AGENTS.md com o catalogo do projeto (RIC-280)
/// e deixa o resto do texto intocado. Saida estavel: mesma entrada, mesmo texto, mesmo hash.
/// </summary>
public class BootstrapDocumentRendererTests
{
  private static readonly Guid Actor = Guid.NewGuid();
  private readonly BootstrapDocumentRenderer _sut = new();

  private const string Template =
    "V={{VERSION}}\n## P\n{{PROJECT}}\n## W\n{{WORKFLOWS}}\n## A\n{{AGENTS}}\n## M\n{{MCP_SERVERS}}\n{{DESCONHECIDO}}";

  private static Project NewProject()
  {
    var project = Project.Create("WorkflowAI", "workflowai", "Orquestrador de agentes", Actor);
    project.AddSubProject("backend", null, "API .NET", null, null, Actor);
    return project;
  }

  private static WorkflowAggregate NewWorkflow(string name, Guid? projectId = null)
  {
    var workflow = WorkflowAggregate.Create(name, "quando a ISSUE | ja vem pronta", EWorkflowType.Simple, EWorkflowContext.Backend, Actor);
    workflow.AddStep(AgentId.CreateNew(), "Product Owner", 1);
    workflow.AddStep(AgentId.CreateNew(), "Requirements Analyst", 2);
    if (projectId is not null)
      workflow.AssignProject(projectId, Actor);
    return workflow;
  }

  private static BootstrapRenderContext Context(
    IReadOnlyList<WorkflowAggregate>? workflows = null,
    IReadOnlyList<Agent>? agents = null,
    IReadOnlyList<McpServer>? servers = null)
    => new(NewProject(), workflows ?? [], agents ?? [], servers ?? []);

  private static BootstrapRenderStamp Stamp(SemanticVersion version)
    => new(version, new DateTime(2026, 10, 2, 9, 30, 0, DateTimeKind.Utc), "Ricardo");

  /// <summary>Sem carimbo, os marcadores volateis ficam no texto: e o nucleo que decide se o
  /// catalogo mudou. Com carimbo, versao, data e autor entram; o slug entra sempre.</summary>
  [Fact]
  public void Render_SemCarimbo_MantemVersaoDataEAutor_EResolveOSlug()
  {
    var core = _sut.Render("{{VERSION}}|{{DATE}}|{{AUTHOR}}|{{PROJECT_SLUG}}", Context(), stamp: null);
    var stamped = _sut.Render("{{VERSION}}|{{DATE}}|{{AUTHOR}}|{{PROJECT_SLUG}}", Context(), Stamp(new SemanticVersion(2, 0, 0)));

    Assert.Equal("{{VERSION}}|{{DATE}}|{{AUTHOR}}|workflowai", core);
    Assert.Equal("2.0.0|2026-10-02 09:30 UTC|Ricardo|workflowai", stamped);
  }

  [Fact]
  public void Render_ResolveVersaoProjetoEDeixaMarcadorDesconhecido()
  {
    var text = _sut.Render(Template, Context(), Stamp(new SemanticVersion(1, 0, 3)));

    Assert.Contains("V=1.0.3", text);
    Assert.Contains("**Projeto:** WorkflowAI (`workflowai`) - Orquestrador de agentes", text);
    Assert.Contains("- `backend`", text);
    Assert.Contains("{{DESCONHECIDO}}", text);
    Assert.DoesNotContain("{{PROJECT}}", text);
  }

  [Fact]
  public void Render_ListaWorkflowsComChaveTituloFasesEEscopo()
  {
    var projectId = Guid.NewGuid();
    var text = _sut.Render(Template, Context(workflows:
    [
      NewWorkflow("middle", projectId),
      NewWorkflow("basic"),
    ]), Stamp(SemanticVersion.Initial));

    var basic = text.IndexOf("| `basic` |", StringComparison.Ordinal);
    var middle = text.IndexOf("| `middle` |", StringComparison.Ordinal);
    Assert.True(basic >= 0 && middle > basic, "ordem alfabetica pela chave de catalogo");
    Assert.Contains("| `basic` | basic |", text);
    Assert.Contains("Product Owner -> Requirements Analyst", text);
    Assert.Contains("| compartilhado |", text);
    Assert.Contains("| projeto |", text);
  }

  /// <summary>A barra vertical quebraria a tabela Markdown; ela e escapada na celula.</summary>
  [Fact]
  public void Render_EscapaBarraVerticalNasCelulas()
  {
    var text = _sut.Render(Template, Context(workflows: [NewWorkflow("basic")]), Stamp(SemanticVersion.Initial));

    Assert.Contains("quando a ISSUE \\| ja vem pronta", text);
  }

  [Fact]
  public void Render_IgnoraSoOInativo_OAtivoSemTextoDigitadoEntraComOCadastro()
  {
    var inativo = NewWorkflow("velho");
    inativo.Deactivate();
    var ativo = NewWorkflow("Basico Frontend");

    var text = _sut.Render(Template, Context(workflows: [inativo, ativo]), Stamp(SemanticVersion.Initial));

    Assert.DoesNotContain("velho", text);
    Assert.Contains("| `basico-frontend` | Basico Frontend | quando a ISSUE \\| ja vem pronta | Product Owner -> Requirements Analyst | compartilhado |", text);
  }

  [Fact]
  public void Render_ListaAgentesEServidoresAtivos()
  {
    var agent = Agent.Create("ProductOwner", "Define o escopo da ISSUE", Actor, "Product Owner");
    var inactiveAgent = Agent.Create("Antigo", "desativado", Actor);
    inactiveAgent.Deactivate();
    var server = McpServer.Create("linear", "http", null, "https://mcp.linear.app", createdBy: Actor);
    var offServer = McpServer.Create("figma", "http", null, "https://x", isActive: false, createdBy: Actor);

    var text = _sut.Render(Template, Context(agents: [agent, inactiveAgent], servers: [server, offServer]), Stamp(SemanticVersion.Initial));

    Assert.Contains("| `ProductOwner` | Product Owner | Define o escopo da ISSUE | compartilhado |", text);
    Assert.DoesNotContain("`Antigo`", text);
    Assert.Contains("| `linear` | Shared | http | 0 | compartilhado |", text);
    Assert.DoesNotContain("`figma`", text);
  }

  [Fact]
  public void Render_EDeterministico()
  {
    var context = Context(workflows: [NewWorkflow("basic")], agents: [Agent.Create("A", "d", Actor)]);

    var first = _sut.Render(Template, context, Stamp(SemanticVersion.Initial));
    var second = _sut.Render(Template, context, Stamp(SemanticVersion.Initial));

    Assert.Equal(first, second);
  }

  [Fact]
  public void Render_TemplateVazio_DevolveVazio()
  {
    Assert.Equal(string.Empty, _sut.Render(string.Empty, Context(), Stamp(SemanticVersion.Initial)));
  }
}
