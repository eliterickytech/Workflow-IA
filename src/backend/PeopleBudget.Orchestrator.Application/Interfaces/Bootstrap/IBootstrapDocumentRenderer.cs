using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.Bootstrap;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Bootstrap;

/// <summary>Catalogo de UM projeto que entra no PROJECT.md: o projeto, os workflows, os agentes
/// e os servidores MCP que ele enxerga (proprios + compartilhados), ja filtrados por ativo.</summary>
public sealed record BootstrapRenderContext(
  Project Project,
  IReadOnlyList<WorkflowAggregate> Workflows,
  IReadOnlyList<Agent> Agents,
  IReadOnlyList<McpServer> McpServers);

/// <summary>Carimbo da renderizacao: versao, data e autor. Sao os marcadores VOLATEIS — mudam a
/// cada versao sem que o catalogo tenha mudado — e por isso ficam fora da comparacao que decide
/// se ha versao nova (ver <c>BootstrapDocument.CoreHash</c>).</summary>
public sealed record BootstrapRenderStamp(SemanticVersion Version, DateTime RenderedAt, string Author);

/// <summary>
/// Resolve os marcadores do modelo de bootstrap. Funcao PURA: recebe o texto, o catalogo e o
/// carimbo e devolve o arquivo final — sem banco, sem disco — para ser testavel e para o
/// servico decidir a versao ANTES de gravar (o numero entra no proprio texto).
/// </summary>
public interface IBootstrapDocumentRenderer
{
  /// <summary>Marcadores que trazem o projeto para o texto. Proibidos no modelo do
  /// <c>AGENTS.md</c>, que e generico; o lugar deles e o <c>PROJECT.md</c>.</summary>
  static readonly IReadOnlyList<string> ProjectPlaceholders =
    ["{{PROJECT_SLUG}}", "{{PROJECT}}", "{{WORKFLOWS}}", "{{AGENTS}}", "{{MCP_SERVERS}}"];

  /// <summary>Marcadores obrigatorios no modelo compartilhado de cada arquivo: sem um deles,
  /// todo projeto perderia uma lista ou a versao em silencio.</summary>
  static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> RequiredPlaceholders =
    new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
      [BootstrapDocument.AgentsFileName] = ["{{VERSION}}"],
      [BootstrapDocument.ProjectFileName] = ["{{PROJECT}}", "{{WORKFLOWS}}", "{{AGENTS}}", "{{MCP_SERVERS}}", "{{VERSION}}"],
    };

  /// <summary>Marcadores opcionais: data e autor da versao, e o slug do projeto (para caminhos)
  /// no <c>PROJECT.md</c>.</summary>
  static readonly IReadOnlyList<string> OptionalPlaceholders =
    ["{{PROJECT_SLUG}}", "{{DATE}}", "{{AUTHOR}}"];

  /// <summary>Renderiza o modelo. Com <paramref name="stamp"/> nulo os marcadores volateis
  /// (<c>{{VERSION}}</c>, <c>{{DATE}}</c>, <c>{{AUTHOR}}</c>) ficam no texto: e a forma
  /// "nucleo", usada so para saber se o catalogo mudou.</summary>
  string Render(string template, BootstrapRenderContext context, BootstrapRenderStamp? stamp);
}
