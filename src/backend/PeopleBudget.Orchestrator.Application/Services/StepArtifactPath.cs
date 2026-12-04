using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Endereco em disco da entrega de um passo (RIC-227, Frente 14). Fonte UNICA da composicao do
/// caminho, usada por quem ESCREVE a entrega ao fim do passo e por quem a REFERENCIA no prompt
/// do passo seguinte — as duas pontas tem que concordar, ou o handoff aponta para um arquivo
/// que nao existe.
/// </summary>
public static class StepArtifactPath
{
  public const string CodeReviewFileName = "code-review.md";

  /// <summary>O parecer do CodeReviewer tem nome canonico independente da configuracao da etapa.</summary>
  public static string? DeclaredForAgent(string? agentName, string? declaredPath)
    => agentName == "CodeReviewer" ? CodeReviewFileName : declaredPath;

  /// <summary>
  /// Compoe o caminho da entrega do passo, ou null quando o passo nao declara artefato ou a
  /// execucao nao tem workspace. A ENTREGA vai para <c>DeliverablesPath</c>
  /// (<c>data/{slug}/out/{ISSUE}</c>); sem ele, cai em <c>ArtifactsPath</c>, efemero — perder o
  /// endereco estavel e melhor que perder o trabalho.
  /// CodeReviewer exige DeliverablesPath: parecer obrigatorio nao cai na pasta efemera.
  /// </summary>
  /// <param name="workspace">Workspace da execucao.</param>
  /// <param name="outputArtifactPath">Caminho relativo declarado no passo.</param>
  /// <param name="activity">Codigo da atividade, que resolve o placeholder {Activity}.</param>
  /// <param name="agentName">Papel do agente para resolver seu artefato obrigatorio.</param>
  public static string? Resolve(
    ExecutionWorkspaceInfo? workspace,
    string? outputArtifactPath,
    string activity,
    string? agentName = null)
  {
    outputArtifactPath = DeclaredForAgent(agentName, outputArtifactPath);
    if (agentName == "CodeReviewer" && string.IsNullOrWhiteSpace(workspace?.DeliverablesPath)) return null;
    if (workspace is null || string.IsNullOrWhiteSpace(outputArtifactPath))
      return null;

    var resolved = outputArtifactPath.Replace("{Activity}", activity, StringComparison.OrdinalIgnoreCase);

    var destination = string.IsNullOrWhiteSpace(workspace.DeliverablesPath)
      ? workspace.ArtifactsPath
      : workspace.DeliverablesPath;

    return string.IsNullOrWhiteSpace(destination)
      ? null
      : Path.Combine(destination, resolved);
  }

  /// <summary>
  /// Mesmo caminho, porem so quando o arquivo JA existe em disco. E o que o handoff por
  /// referencia precisa: mandar o passo seguinte abrir um arquivo ausente troca contexto por
  /// uma ida em falso.
  /// </summary>
  /// <param name="workspace">Workspace da execucao.</param>
  /// <param name="outputArtifactPath">Caminho relativo declarado no passo.</param>
  /// <param name="activity">Codigo da atividade, que resolve o placeholder {Activity}.</param>
  /// <param name="agentName">Papel do agente para resolver seu artefato obrigatorio.</param>
  public static string? ResolveExisting(
    ExecutionWorkspaceInfo? workspace,
    string? outputArtifactPath,
    string activity,
    string? agentName = null)
  {
    var path = Resolve(workspace, outputArtifactPath, activity, agentName);

    try
    {
      return path is not null && File.Exists(path) ? path : null;
    }
    catch (Exception)
    {
      return null;
    }
  }
}
