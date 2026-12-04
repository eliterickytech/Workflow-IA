using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Application.Models.Execution;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Execution;

/// <summary>
/// Ajusta o workspace da EXECUCAO para o repositorio do RAMO que o step atende (RIC-234).
///
/// <para>Uma execucao tem um <see cref="ExecutionWorkspaceInfo"/> so, com um
/// <c>RepositoryPath</c>. Numa atividade fullstack o fan-out abre dois ramos e ambos herdavam
/// esse mesmo caminho — resolvido para o PRIMEIRO subprojeto da lista.</para>
///
/// <para>Medido em 09/08/2026: o prompt do <c>FrontendSpecialist</c> trouxe
/// <c>RepositoryPath</c> do `hr-peoplebudget-management`, <c>REPOSITORY INDEX</c> com 24
/// arquivos `.cs` e zero `.ts`/`.html`, e <c>RELEVANT KNOWLEDGE</c> sobre `Startup.cs` e
/// `MediatorModule` — para o agente que ia editar `jobs.component.html`. Ele gastou 29 comandos
/// apontando para fora do diretorio onde o orquestrador o colocou.</para>
///
/// <para>Corrigir aqui conserta tres coisas de uma vez: o caminho, o indice do repositorio e a
/// busca do RAG derivam todos do <c>RepositoryPath</c>.</para>
/// </summary>
public interface IStepWorkspaceResolver
{
  /// <summary>
  /// Devolve o workspace que o step deve enxergar.
  ///
  /// <para>Subprojetos da atividade prevalecem sobre o escopo padrao do agente. Caminho ausente,
  /// ambiguo ou indisponivel no host impede a chamada; nunca redireciona para outro repositorio.</para>
  /// </summary>
  /// <param name="executionWorkspace">Workspace resolvido para a execucao.</param>
  /// <param name="subProjectScope">Nome do subprojeto do agente (<c>Agent.SubProjectScope</c>).</param>
  Task<ExecutionWorkspaceInfo?> ResolveForStepAsync(
    ExecutionWorkspaceInfo? executionWorkspace,
    string? subProjectScope,
    Guid? ownerUserId,
    CancellationToken ct = default,
    IReadOnlyCollection<string>? projectReferences = null,
    Guid? projectId = null,
    bool allowMultipleRepositories = false,
    bool requiresRepository = false);
}
