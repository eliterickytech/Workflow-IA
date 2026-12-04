namespace PeopleBudget.Orchestrator.Application.Interfaces.Activities;

/// <summary>
/// Grava no cadastro da atividade os subprojetos que o AGENTE ARQUITETO declarou impactados
/// (RIC-227).
///
/// Quem decide o impacto e o Arquiteto, durante o fluxo: ele classifica a atividade em
/// backend, frontend ou fullstack e escolhe os repositorios. A atividade normalmente nasce
/// sem essa informacao, e ate aqui a decisao dele morria no texto da etapa — nao voltava
/// para o cadastro nem alcancava as etapas seguintes.
/// </summary>
public interface IActivityImpactSync
{
  /// <summary>
  /// Resolve os nomes declarados contra os subprojetos do projeto e grava na atividade.
  /// </summary>
  /// <param name="activityId">Atividade dona da execucao. No-op quando nula.</param>
  /// <param name="subProjectNames">Nomes declarados pelo Arquiteto (ex.: Library, Management).</param>
  /// <param name="updatedBy">Quem fica registrado como autor da atualizacao.</param>
  /// <param name="ct">Cancelamento.</param>
  /// <returns>Os nomes efetivamente reconhecidos no cadastro; vazio quando nada casou.</returns>
  Task<IReadOnlyCollection<string>> ApplyAsync(
    Guid? activityId,
    IReadOnlyCollection<string> subProjectNames,
    Guid updatedBy,
    CancellationToken ct = default);
}
