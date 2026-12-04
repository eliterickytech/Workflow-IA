using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
namespace PeopleBudget.Orchestrator.Application.Models.CatalogSync;

/// <summary>
/// Contexto de um run OnActivity do motor (RIC-179, ADR-001): a projecao por
/// atividade deixa de ser um caminho paralelo e vira um run do proprio sync, com
/// raiz-alvo no CWD do subprojeto e recorte pelos agentes da atividade. Runs com
/// contexto usam as familias Trigger=OnActivity, gravam historico normal em
/// catalog_sync_runs e NAO tocam o status cacheado (que reflete a raiz do hub).
/// </summary>
/// <param name="TargetRoot">
/// Raiz onde a projecao e escrita. <c>null</c> significa <b>a raiz do hub</b>, resolvida pela
/// Infrastructure — e o que a materializacao de artefatos de atividade (RIC-233) usa, porque
/// <c>data/</c> e <c>.ai/</c> reais vivem no hub e nao podem ser espalhados por worktree.
/// Preencher so quando a projecao deve cair no CWD de um subprojeto (RIC-179).
///
/// <para>Fica aqui, e nao no chamador, para a Application nao precisar sondar o disco em busca
/// da raiz: localizar diretorio e assunto de Infrastructure.</para>
/// </param>
/// <param name="Issue">Chave da ISSUE que recorta a projecao.</param>
/// <param name="AgentIds">Agentes da atividade, para as familias que projetam por recorte.</param>
public sealed record CatalogSyncActivityContext(
  string? TargetRoot,
  string Issue,
  IReadOnlyCollection<Guid> AgentIds);
