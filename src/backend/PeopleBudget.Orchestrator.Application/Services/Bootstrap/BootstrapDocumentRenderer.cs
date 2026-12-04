using System.Globalization;
using System.Text;
using PeopleBudget.Orchestrator.Application.Interfaces.Bootstrap;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.Application.Services.Bootstrap;

/// <summary>
/// Resolve os marcadores do AGENTS.md com o catalogo do projeto. Saida em Markdown ASCII,
/// porque o arquivo renderizado passa pelo mesmo guardrail de markdown que qualquer outro
/// arquivo do repositorio.
///
/// <para>A ordem das listas e alfabetica e estavel de proposito: o hash do conteudo e o que
/// decide se ha versao nova, e uma ordem que dependesse do banco faria o arquivo "mudar"
/// sem nenhum cadastro ter mudado.</para>
/// </summary>
public sealed class BootstrapDocumentRenderer : IBootstrapDocumentRenderer
{
  private const int DescriptionLimit = 160;
  private const string Empty = "_(nenhum item cadastrado para este projeto)_";

  public string Render(string template, BootstrapRenderContext context, BootstrapRenderStamp? stamp)
  {
    if (string.IsNullOrEmpty(template))
      return string.Empty;

    var text = template
      .Replace("{{PROJECT_SLUG}}", context.Project.Slug, StringComparison.Ordinal)
      .Replace("{{PROJECT}}", RenderProject(context.Project), StringComparison.Ordinal)
      .Replace("{{WORKFLOWS}}", RenderWorkflows(context.Workflows), StringComparison.Ordinal)
      .Replace("{{AGENTS}}", RenderAgents(context.Agents), StringComparison.Ordinal)
      .Replace("{{MCP_SERVERS}}", RenderMcpServers(context.McpServers), StringComparison.Ordinal);

    if (stamp is null)
      return text;

    return text
      .Replace("{{VERSION}}", stamp.Version.ToString(), StringComparison.Ordinal)
      .Replace("{{DATE}}", stamp.RenderedAt.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture), StringComparison.Ordinal)
      .Replace("{{AUTHOR}}", Cell(stamp.Author), StringComparison.Ordinal);
  }

  /// <summary>Bloco do projeto: nome, slug, descricao e subprojetos ativos com stack e caminho de repositorio.</summary>
  public static string RenderProject(Project project)
  {
    var text = new StringBuilder();
    text.Append("**Projeto:** ").Append(Cell(project.Name))
      .Append(" (`").Append(project.Slug).Append("`)");
    if (!string.IsNullOrWhiteSpace(project.Description))
      text.Append(" - ").Append(Cell(project.Description));
    text.AppendLine();
    if (project.Tracker is { } tracker)
      text.Append("**Rastreador de issues:** ").AppendLine(tracker.ToString());
    if (project.Repository is { } repository)
      text.Append("**Repositorio de codigo:** ").AppendLine(repository.ToString());
    text.AppendLine();

    var subProjects = project.SubProjects
      .Where(s => s.IsActive)
      .OrderBy(s => s.Name, StringComparer.Ordinal)
      .ToList();

    text.AppendLine("Subprojetos:");
    if (subProjects.Count == 0)
    {
      text.Append("- ").AppendLine(Empty);
      return text.ToString().TrimEnd();
    }

    foreach (var sub in subProjects)
    {
      text.Append("- `").Append(sub.Name).Append('`');
      if (!string.IsNullOrWhiteSpace(sub.DisplayName) && sub.DisplayName != sub.Name)
        text.Append(" (").Append(Cell(sub.DisplayName)).Append(')');
      if (!string.IsNullOrWhiteSpace(sub.StackKey))
        text.Append(" - stack `").Append(sub.StackKey).Append('`');
      if (!string.IsNullOrWhiteSpace(sub.RepoPath))
        text.Append(" - repositorio `").Append(sub.RepoPath.Replace('\\', '/')).Append('`');
      if (sub.IsDefault)
        text.Append(" [padrao]");
      text.AppendLine();
    }

    return text.ToString().TrimEnd();
  }

  /// <summary>Tabela dos workflows ativos, injetada a cada sincronizacao. Titulo, quando usar e
  /// fases saem do cadastro (nome, descricao e grafo); nada e digitado a parte.</summary>
  public static string RenderWorkflows(IReadOnlyList<WorkflowAggregate> workflows)
  {
    var rows = workflows
      .Where(w => w.IsActive)
      .OrderBy(w => w.CatalogKey ?? w.Name, StringComparer.Ordinal)
      .ToList();
    if (rows.Count == 0)
      return Empty;

    var text = new StringBuilder();
    text.AppendLine("| Chave | Titulo | Quando usar | Fases | Escopo |");
    text.AppendLine("|---|---|---|---|---|");
    foreach (var w in rows)
    {
      text.Append("| `").Append(w.CatalogKey ?? w.Name).Append("` | ")
        .Append(Cell(w.CatalogTitle)).Append(" | ")
        .Append(Cell(w.CatalogUseWhen)).Append(" | ")
        .Append(w.CatalogPhases.Count == 0 ? "-" : Cell(string.Join(" -> ", w.CatalogPhases))).Append(" | ")
        .Append(Scope(w.ProjectId)).AppendLine(" |");
    }

    return text.ToString().TrimEnd();
  }

  /// <summary>Tabela dos agentes ativos do projeto e do catalogo compartilhado.</summary>
  public static string RenderAgents(IReadOnlyList<Agent> agents)
  {
    var rows = agents
      .Where(a => a.IsActive)
      .OrderBy(a => a.Name, StringComparer.Ordinal)
      .ToList();
    if (rows.Count == 0)
      return Empty;

    var text = new StringBuilder();
    text.AppendLine("| Agente | Nome de exibicao | Descricao | Escopo |");
    text.AppendLine("|---|---|---|---|");
    foreach (var a in rows)
    {
      text.Append("| `").Append(a.Name).Append("` | ")
        .Append(Cell(a.DisplayName)).Append(" | ")
        .Append(Cell(a.Description)).Append(" | ")
        .Append(Scope(a.ProjectId)).AppendLine(" |");
    }

    return text.ToString().TrimEnd();
  }

  /// <summary>Tabela dos servidores MCP ativos que o gateway anuncia para este projeto.</summary>
  public static string RenderMcpServers(IReadOnlyList<McpServer> servers)
  {
    var rows = servers
      .Where(s => s.IsActive)
      .OrderBy(s => s.Name, StringComparer.Ordinal)
      .ToList();
    if (rows.Count == 0)
      return Empty;

    var text = new StringBuilder();
    text.AppendLine("| Servidor | Categoria | Transporte | Tools | Escopo |");
    text.AppendLine("|---|---|---|---|---|");
    foreach (var s in rows)
    {
      text.Append("| `").Append(s.Name).Append("` | ")
        .Append(s.Category).Append(" | ")
        .Append(Cell(s.Transport)).Append(" | ")
        .Append(s.Tools.Count).Append(" | ")
        .Append(Scope(s.ProjectId)).AppendLine(" |");
    }

    return text.ToString().TrimEnd();
  }

  private static string Scope(Guid? projectId) => projectId is null ? "compartilhado" : "projeto";

  /// <summary>Celula de tabela: uma linha so, sem a barra vertical que quebraria a tabela,
  /// cortada no limite para o arquivo continuar legivel.</summary>
  private static string Cell(string? value)
  {
    if (string.IsNullOrWhiteSpace(value))
      return "-";

    var flat = value.Replace("\r", " ").Replace("\n", " ").Replace("|", "\\|").Trim();
    while (flat.Contains("  ", StringComparison.Ordinal))
      flat = flat.Replace("  ", " ", StringComparison.Ordinal);

    return flat.Length <= DescriptionLimit ? flat : flat[..(DescriptionLimit - 3)] + "...";
  }
}
