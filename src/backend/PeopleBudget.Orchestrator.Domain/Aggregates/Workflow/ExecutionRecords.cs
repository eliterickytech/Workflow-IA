using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// Anomalia de fluxo detectada durante a execucao. Distinta de falha: a execucao
/// continua, mas o operador precisa saber antes de aprovar o proximo gate.
/// </summary>
/// <param name="Code">Identificador estavel da anomalia, para agrupar e tratar.</param>
/// <param name="Target">Onde foi detectada (ex.: "step 4 - ExpertDeveloper").</param>
/// <param name="Message">Texto que o operador le na tela.</param>
/// <param name="DetectedAt">Momento da deteccao.</param>
public record ExecutionHealthWarning(
  string Code,
  string Target,
  string Message,
  DateTime DetectedAt);

/// <param name="ArtifactsPath">
/// Area de trabalho DESCARTAVEL da execucao (<c>pb-exec/{id}/artifacts</c>): rascunho, saida
/// intermediaria, o que so interessa enquanto a execucao roda.
/// </param>
/// <param name="DeliverablesPath">
/// Onde vive a ENTREGA da atividade: <c>data/{slug}/out/{ISSUE}</c> (RIC-227, Frente 14).
///
/// <para>Ate aqui os dois eram a mesma pasta, e a entrega ia junto com o rascunho para um
/// diretorio efemero por execucao. Na pratica isso significava que contexto de negocio, SDD,
/// ADRs e ata de cada rodada caiam num canto diferente — duas execucoes da mesma issue nao se
/// encontravam, e nada disso ficava versionado. O caminho estavel por ISSUE ja era a convencao
/// do projeto (AGENTS.md e skills), so que nenhuma linha do runtime a conhecia: por isso o
/// harness gravava certo e o Modelo A gravava em <c>C:\pb-exec</c>, um default que ninguem
/// escolheu.</para>
/// </param>
/// <param name="KnowledgeBasePath">
/// Raiz da base de conhecimento — o repo cadastrado como subprojeto <c>AI</c>, de onde saem
/// <c>.ai/_shared/skills</c>, <c>.ai/{slug}/stack</c> e os guardrails (RIC-227).
///
/// <para>Sem este endereco no envelope o agente DEDUZ a base a partir do repositorio onde
/// esta pisando. Medido em 05/08: o Product Owner comecou procurando
/// <c>hr-peoplebudget-management\.ai\_shared\skills</c>, que nao existe, e gastou nove chamadas
/// de ferramenta — glob sem resultado, leitura negada, listagem da raiz — ate achar o hub por
/// tentativa e erro. O caminho ja estava cadastrado o tempo todo.</para>
/// </param>
public record ExecutionWorkspaceInfo(
  string RootPath,
  string SourceRepositoryPath,
  string RepositoryPath,
  string WorkingBranch,
  string ArtifactsPath,
  string LogsPath,
  string DeliverablesPath = "",
  string KnowledgeBasePath = "")
{
  public Guid? SubProjectId { get; init; }
  public string? SubProjectName { get; init; }
}

public record ExecutionActionResult(
  Guid ActionId,
  string ActionType,
  string Target,
  string Status,
  string? Output,
  string? Error,
  DateTime StartedAt,
  DateTime CompletedAt);

public record ExecutionArtifact(
  Guid ArtifactId,
  string Name,
  string Path,
  string ArtifactType,
  DateTime CreatedAt);
