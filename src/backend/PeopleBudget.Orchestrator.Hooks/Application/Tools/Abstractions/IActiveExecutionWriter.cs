using System.Text.Json.Nodes;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

/// <summary>Dados minimos da execucao ativa gravados no estado local.</summary>
/// <param name="Issue">Chave da ISSUE em trabalho.</param>
/// <param name="ActivityId">Guid da Activity cadastrada no portal.</param>
/// <param name="ExecutionId">Guid da execucao devolvido pela API.</param>
/// <param name="StartedAt">Inicio em ISO-8601.</param>
public sealed record ActiveExecutionSnapshot(
  string Issue,
  string ActivityId,
  string ExecutionId,
  string StartedAt);

/// <summary>
/// Escrita do estado da execucao ativa em <c>~/.peoplebudget/active-execution.json</c> —
/// o arquivo que TODOS os guardrails de workflow consultam.
///
/// <para>Existe porque o contrato estava partido (RIC-237): o <c>track_activity</c> gravava
/// apenas o espelho em <c>data/{slug}/out/{ISSUE}/tracking.json</c>, enquanto os hooks liam
/// este outro arquivo — que nenhum codigo escrevia. Com <c>HasActiveExecution</c> sempre
/// falso, seis hooks decidiam "nao faco nada" a cada disparo, em silencio, e uma atividade
/// corretamente registrada na API seguia invisivel para os guardrails.</para>
///
/// <para>A leitura vive na mesma implementacao: um caminho de arquivo, um parser, uma nocao
/// de merge. Separar as duas metades foi justamente o que produziu a divergencia.</para>
/// </summary>
public interface IActiveExecutionWriter
{
  /// <summary>Grava o estado inicial, substituindo o que houver.</summary>
  /// <param name="snapshot">Dados da execucao recem-iniciada.</param>
  void Write(ActiveExecutionSnapshot snapshot);

  /// <summary>
  /// Mescla uma chave no estado existente, preservando as demais — inclusive as flags de
  /// dedupe que os hooks gravam entre uma transicao e outra. Sem estado no disco, nao faz nada:
  /// criar o arquivo aqui produziria execucao ativa sem execucao registrada.
  /// </summary>
  /// <param name="key">Chave a mesclar.</param>
  /// <param name="value">Valor; <c>null</c> grava JSON null.</param>
  void Patch(string key, JsonNode? value);

  /// <summary>Remove o estado. Silencioso quando ja nao existe.</summary>
  void Clear();
}
