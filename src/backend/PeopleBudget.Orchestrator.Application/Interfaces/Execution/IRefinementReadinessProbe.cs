using PeopleBudget.Orchestrator.Application.Models.Execution;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Execution;

/// <summary>
/// Responde se o refinamento tecnico da atividade ja existe e se e bom o bastante para o
/// step seguinte apenas validar, em vez de produzir tudo de novo (RIC-233).
///
/// <para>A pergunta e respondida em CODIGO, antes de a CLI ser invocada: a nota de aderencia
/// ja esta gravada no step anterior e a existencia do pacote e leitura de disco. Delegar isso
/// ao agente custaria uma volta de loop — e uma volta custa mais do que carregar a secao
/// inteira do prompt em todas as voltas, porque o prompt vai cacheado e a volta nao.</para>
///
/// <para>Motivo de existir: na execucao de 09/08/2026 o SystemsArchitect gastou 57 voltas e
/// 5,18 milhoes de tokens reescrevendo um refinamento que o proprio prompt informava estar
/// publicado com 100% de entendimento e zero pendencias.</para>
/// </summary>
public interface IRefinementReadinessProbe
{
  /// <summary>
  /// Avalia a atividade. Nunca lanca: problema de leitura vira
  /// <see cref="RefinementReadiness.None"/>, que preserva o comportamento atual — falhar a
  /// sonda nao pode impedir o step de rodar.
  /// </summary>
  /// <param name="deliverablesPath">Pasta de entregas da atividade, de
  /// <c>Execution.Workspace.DeliverablesPath</c>.</param>
  /// <param name="previousStepFields">Campos estruturados emitidos pelos steps ja concluidos,
  /// do mais recente para o mais antigo.</param>
  RefinementReadiness Probe(
    string? deliverablesPath,
    IReadOnlyList<IReadOnlyDictionary<string, IReadOnlyList<string>>?> previousStepFields);

  /// <summary>
  /// Inventario da pasta de entregas: nome e tamanho de cada arquivo, ordenado por nome.
  ///
  /// <para>Existe porque o agente gastava VOLTAS descobrindo o que ha na pasta. Medido na
  /// execucao de 09/08/2026: tres das 57 voltas do SystemsArchitect foram <c>ls</c>,
  /// <c>ls -la</c> e <c>wc -l *.md</c> — a 90 mil tokens cada, para obter uma lista de nomes.
  /// No prompt a mesma lista custa ~200 tokens, e vai cacheada.</para>
  ///
  /// <para>Lista vazia quando a pasta nao existe ou nao pode ser lida — ausencia de inventario
  /// devolve o agente ao comportamento de hoje, que e procurar.</para>
  /// </summary>
  /// <param name="max">Teto de entradas. O excedente NAO e omitido em silencio: o chamador
  /// recebe a contagem real em <see cref="ActivityArtifacts.Total"/> para poder avisar.</param>
  ActivityArtifacts ListArtifacts(string? deliverablesPath, int max = 40);
}
