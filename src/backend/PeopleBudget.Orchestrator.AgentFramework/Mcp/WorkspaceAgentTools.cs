using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;

namespace PeopleBudget.Orchestrator.AgentFramework.Mcp;

public sealed class WorkspaceAgentTools(IWorkspaceToolRunner runner)
{
  public IReadOnlyList<AITool> Create(AgentExecutionRequest request, ProvidedAgentTools sink)
  {
    if (request.Workspace is null) return [];
    var context = new WorkspaceToolContext(request.Workspace, request.Agent.Name, request.Activity, request.UserId, request.ExecutionId);

    async Task<string> Invoke(WorkspaceToolCall call, CancellationToken ct)
    {
      var result = await runner.InvokeAsync(context, call, ct);
      sink.Record(result);
      return result.Success ? result.Output : "ERRO: " + result.Error;
    }

    return [
      AIFunctionFactory.Create((string root, string path, CancellationToken ct) => Invoke(new("list", root, path), ct),
        "workspace_list", "Lista arquivos da atividade. root: repository, deliverables ou knowledge. path relativo, ponto para raiz."),
      AIFunctionFactory.Create((string root, string path, CancellationToken ct) => Invoke(new("read", root, path), ct),
        "workspace_read", "Le um arquivo UTF-8 e devolve conteudo e hash. Caminho relativo a repository, deliverables ou knowledge."),
      AIFunctionFactory.Create((string root, string path, string content, string? expectedHash, CancellationToken ct) => Invoke(new("write", root, path, content, expectedHash), ct),
        "workspace_write", "Grava arquivo no repository ou deliverables. Para arquivo existente, expectedHash e o hash da ultima leitura. Novo arquivo usa null. Passa pelos hooks de protecao."),
      AIFunctionFactory.Create((string root, string path, string expectedHash, CancellationToken ct) => Invoke(new("delete", root, path, ExpectedHash: expectedHash), ct),
        "workspace_delete", "Remove um arquivo autorizado, apos leitura para obter expectedHash. Passa pelos hooks de protecao."),
      AIFunctionFactory.Create((string command, string path, int timeoutSeconds, CancellationToken ct) => Invoke(new("run", Path: path, Command: command, TimeoutSeconds: timeoutSeconds), ct),
        "workspace_run", "Executa comando no repositorio da atividade (PowerShell no Windows, sh em Unix), com hooks de protecao, limite de tempo (1 a 600 segundos) e saida limitada. path relativo ao repositorio.")
    ];
  }
}
