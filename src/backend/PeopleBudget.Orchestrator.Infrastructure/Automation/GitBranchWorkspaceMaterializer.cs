using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.Automation;

/// <summary>
/// A preparacao de Git pertence ao implementador com a classificacao da ISSUE e o cadastro do
/// Portal. O envelope contem apenas o nome pretendido: criar worktree a partir do HEAD atual
/// escolheria uma base sem saber se a atividade e hotfix. Nunca altera ou apaga diretorios.
/// </summary>
public class GitBranchWorkspaceMaterializer(IOptions<ExecutionAutomationSettings> settings) : IGitBranchWorkspaceMaterializer
{
  public Task<RepositoryCommandResult> MaterializeAsync(ExecutionWorkspaceInfo workspace, CancellationToken ct = default)
  {
    ct.ThrowIfCancellationRequested();
    var now = DateTime.UtcNow;
    var reason = string.IsNullOrWhiteSpace(workspace.SourceRepositoryPath)
      ? "Source repository path is not available."
      : settings.Value.EnableGitBranch
        ? "Criacao automatica sem classificacao da ISSUE nao permitida. O agente de implementacao prepara ou reutiliza a branch com a habilidade de Git cadastrada no Portal: hotfix de master/main, normal de dev/develop. Nenhum worktree foi criado a partir do HEAD atual."
        : "Materializacao automatica desligada. O agente de implementacao prepara ou reutiliza a branch da ISSUE com a habilidade de Git cadastrada no Portal, antes de editar codigo. Nao depende de etapa de Arquiteto.";
    return Task.FromResult(new RepositoryCommandResult("repository.branch.materialize",
      string.IsNullOrWhiteSpace(workspace.SourceRepositoryPath) ? workspace.RootPath : workspace.SourceRepositoryPath,
      "Skipped", reason, null, now, now));
  }
}