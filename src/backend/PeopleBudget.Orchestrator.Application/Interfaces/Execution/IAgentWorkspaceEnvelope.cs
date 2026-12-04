using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Models.Cli;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Execution;

/// <summary>
/// Monta, na raiz do workspace da execucao, o ENVELOPE que o agente enxerga no disco:
/// apenas as skills atribuidas a ele.
///
/// <para>Existe por causa da Frente 7 (RIC-227). O cwd de um passo deixou de cair no
/// repositorio do orquestrador — la o agente encontrava, junto das skills legitimas, o
/// AGENTS.md e as skills <c>workflow-*</c>, e concluia que conduzir o fluxo inteiro fazia
/// parte do papel. Mas o workspace neutro nasce vazio, e um Product Owner sem
/// <c>jira-connector</c> nao consegue ler a issue na fonte. O envelope resolve os dois
/// lados: o agente encontra o que precisa e nao encontra o manual de como ser o
/// orquestrador.</para>
/// </summary>
public interface IAgentWorkspaceEnvelope
{
  /// <summary>Materializa e retorna somente o conteudo atual das skills autorizadas do Portal.</summary>
  Task<IReadOnlyList<CliSkillResource>> MaterializeResourcesAsync(
    Agent agent, string workspaceRoot, Guid? projectId, CancellationToken ct = default);

  /// <summary>
  /// Materializa as skills do agente em <c>{workspaceRoot}/.claude/skills/</c> e devolve os
  /// nomes efetivamente copiados. Idempotente: reescreve o que ja existia.
  /// </summary>
  Task<IReadOnlyList<string>> MaterializeAsync(
    Agent agent,
    string workspaceRoot,
    CancellationToken ct = default);

  /// <summary>
  /// Materializa conteudo e anexos atuais do Portal, filtrando as skills pelo projeto da
  /// execucao e seus requisitos. Nao copia procedimentos de projecoes locais.
  /// </summary>
  Task<IReadOnlyList<string>> MaterializeAsync(
    Agent agent,
    string workspaceRoot,
    Guid? projectId,
    CancellationToken ct = default);
}
