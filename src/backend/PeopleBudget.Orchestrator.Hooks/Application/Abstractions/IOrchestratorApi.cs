namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>Snapshot da execucao no portal (GET /api/executions/{id}).</summary>
public sealed record ExecutionSnapshot(
  string? Status,
  string? CurrentStepOrder,
  string? ActivityId,
  int SubProjectCount);

/// <summary>Spec de artefato de saida de um agente (Agent.outputs[], RIC-73).</summary>
public sealed record AgentOutputSpec(string Name, string Type, bool Required);

/// <summary>Flag de gate HITL de um step do workflow (WorkflowStep.requiresApproval).</summary>
public sealed record WorkflowGateInfo(int Order, string AgentName, bool RequiresApproval, string StepType);

/// <summary>Entrada de catalogo de um workflow (RIC-110): title que ANTES vivia em
/// config.json -> workflows.catalog. Consumida pelo gate de workflow.</summary>
public sealed record WorkflowCatalogEntry(string Name, string Title);

/// <summary>Por que o catalogo de workflows nao pode ser lido (RIC-180). Sem isto,
/// erro de infraestrutura e catalogo legitimamente vazio produziam a MESMA mensagem
/// no gate ("catalogo vazio"), escondendo token vencido e API fora do ar.</summary>
public enum EWorkflowCatalogFailure
{
  /// <summary>Leitura bem-sucedida (a lista pode estar vazia por si so).</summary>
  None = 0,
  /// <summary>Sem token em ~/.peoplebudget ou token vencido.</summary>
  MissingToken = 1,
  /// <summary>API nao respondeu (offline, DNS, timeout de 5s).</summary>
  ApiUnreachable = 2,
  /// <summary>API respondeu 401/403: token invalido para o ambiente.</summary>
  Unauthorized = 3,
  /// <summary>API respondeu erro (4xx/5xx fora de 401/403).</summary>
  ApiError = 4,
  /// <summary>Resposta em formato inesperado (nao e um array JSON).</summary>
  InvalidPayload = 5,
}

/// <summary>Resultado da leitura do catalogo (RIC-180): a lista E o motivo de falha.
/// <see cref="EWorkflowCatalogFailure.None"/> com <see cref="Entries"/> vazio
/// significa catalogo realmente vazio — informacao que o <c>null</c> anterior
/// nao carregava.</summary>
public sealed record WorkflowCatalogResult(
  IReadOnlyList<WorkflowCatalogEntry> Entries,
  EWorkflowCatalogFailure Failure = EWorkflowCatalogFailure.None)
{
  public static WorkflowCatalogResult Ok(IReadOnlyList<WorkflowCatalogEntry> entries) => new(entries);

  public static WorkflowCatalogResult Failed(EWorkflowCatalogFailure failure)
    => new(Array.Empty<WorkflowCatalogEntry>(), failure);

  public bool IsAvailable => Failure == EWorkflowCatalogFailure.None;
}

/// <summary>Workspace do usuario no projeto ativo (RIC-219): o subprojeto PADRAO do
/// projeto e onde ele fica NESTA maquina. <c>Path</c> null = o usuario ainda nao
/// cadastrou o caminho em Configuracao pessoal.</summary>
public sealed record WorkspaceInfo(
  string ProjectId,
  string ProjectName,
  string SubProjectId,
  string SubProjectName,
  string? Path);

/// <summary>Projeto acessivel na sessao (GET /api/users/me/session-context).</summary>
public sealed record SessionProject(string Id, string Name, string Slug, string Role, bool IsActive);

/// <summary>Subprojeto do projeto ativo somado ao caminho local. <paramref name="Path"/>
/// null = caminho nao cadastrado nesta maquina.</summary>
public sealed record SessionSubProject(
  string Id, string Name, string? StackKey, bool IsDefault, string? Path, bool IsKnowledgeBaseHub);

/// <summary>Workflow oferecivel na sessao, ja recortado pelo projeto ativo.</summary>
public sealed record SessionWorkflow(string Name, string Title, string? UseWhen, bool IsShared);

/// <summary>Arquivo de bootstrap do projeto ativo no banco (RIC-280): versao e hash canonico da
/// renderizacao corrente, para o hook comparar com o arquivo em disco sem baixar o texto.</summary>
public sealed record SessionBootstrapFile(string FileName, string Version, string? ContentHash);

/// <summary>
/// Contexto de bootstrap da sessao (RIC-236): o retrato do usuario que o
/// <c>AGENTS.md</c> antes tinha hardcoded.
/// </summary>
public sealed record SessionContext(
  string UserId,
  string Email,
  string DisplayName,
  IReadOnlyList<string> Squads,
  IReadOnlyList<SessionProject> Projects,
  SessionProject? ActiveProject,
  IReadOnlyList<SessionSubProject> SubProjects,
  IReadOnlyList<SessionWorkflow> Workflows,
  IReadOnlyList<SessionBootstrapFile>? BootstrapFiles = null);

/// <summary>
/// Por que o contexto de sessao nao pode ser lido. Reaproveita a mesma disciplina da
/// RIC-180: falha de infraestrutura NUNCA vira "contexto vazio", senao o agente
/// apresentaria uma lista de projetos inexistente como se fosse a verdade do banco.
/// </summary>
public enum ESessionContextFailure
{
  /// <summary>Leitura bem-sucedida.</summary>
  None = 0,
  /// <summary>Sem sessao do Portal em ~/.peoplebudget, ou token vencido.</summary>
  MissingToken = 1,
  /// <summary>API nao respondeu (offline, DNS, timeout).</summary>
  ApiUnreachable = 2,
  /// <summary>API recusou o token (401/403).</summary>
  Unauthorized = 3,
  /// <summary>API respondeu erro (4xx/5xx fora de 401/403).</summary>
  ApiError = 4,
  /// <summary>Resposta em formato inesperado.</summary>
  InvalidPayload = 5,
}

/// <summary>Resultado da leitura do contexto: o dado E o motivo da falha. Nunca
/// null — quem consome precisa distinguir "usuario sem projeto" de "nao consegui
/// perguntar ao banco".</summary>
public sealed record SessionContextResult(
  SessionContext? Context,
  ESessionContextFailure Failure = ESessionContextFailure.None)
{
  public static SessionContextResult Ok(SessionContext context) => new(context);

  public static SessionContextResult Failed(ESessionContextFailure failure) => new(null, failure);

  public bool IsAvailable => Failure == ESessionContextFailure.None && Context is not null;
}

/// <summary>
/// Por que a leitura do contrato de saida do agente falhou. Sem isso, "API fora do ar",
/// "voce nao tem permissao" e "esse agente nao declara outputs" viram a mesma mensagem — e
/// o operador tenta consertar a coisa errada (RIC-227).
/// </summary>
public enum AgentOutputsFailure
{
  /// <summary>Trouxe os outputs, ou nem foi chamado ainda.</summary>
  None = 0,

  /// <summary>Nao ha sessao carregada: sem token nem da para tentar.</summary>
  NoSession = 1,

  /// <summary>API nao respondeu (offline, timeout, erro de rede).</summary>
  Unreachable = 2,

  /// <summary>Sessao expirada — a API respondeu 401.</summary>
  Unauthorized = 3,

  /// <summary>A API respondeu 403: a sessao existe, mas o perfil nao alcanca o catalogo de
  /// agentes. Reiniciar a API ou refazer login NAO resolve.</summary>
  Forbidden = 4,

  /// <summary>A API respondeu, mas o agente nao existe ou nao declara outputs para a
  /// variante do workflow.</summary>
  NoOutputsDeclared = 5,
}

/// <summary>
/// Porta de leitura da API do orquestrador. Null em QUALQUER falha (offline,
/// sem token, timeout, 4xx/5xx) — os hooks degradam silenciosamente.
/// </summary>
public interface IOrchestratorApi
{
  ExecutionSnapshot? GetExecution(string executionId);

  /// <summary>Outputs do agente via catalogo de agentes (GET /api/agents), RIC-101.
  /// O <paramref name="agentId"/> vem com sufixo de variante (<c>product_owner_basic</c>) e e
  /// resolvido para o nome canonico (<c>ProductOwner</c>); os outputs sao filtrados pela
  /// <paramref name="workflowVariant"/> (output sem variantes declaradas vale para todas). Null
  /// quando a API esta indisponivel, o agente nao existe ou nao tem outputs cadastrados.</summary>
  IReadOnlyList<AgentOutputSpec>? GetAgentOutputs(string agentId, string? workflowVariant);

  /// <summary>
  /// Por que a ultima chamada de <see cref="GetAgentOutputs"/> nao trouxe nada (RIC-227).
  ///
  /// Existe porque as tres causas — API fora, permissao negada e agente sem outputs — caiam
  /// todas no mesmo <c>null</c>, e a mensagem ao operador culpava a API. Na execucao de
  /// 02/08 a causa real era **403** no <c>/api/agents</c>: a validacao de conclusao de etapa
  /// ficou desligada e ninguem percebeu, porque a mensagem mandava reiniciar a API e refazer
  /// login — o que nao resolvia nada.
  /// </summary>
  AgentOutputsFailure LastAgentOutputsFailure { get; }

  /// <summary>Steps do workflow pelo NOME (ex.: <c>basic</c>) com o flag
  /// <c>requiresApproval</c> de cada um (GET /api/workflows). Leitura FRESCA a cada
  /// chamada — o usuario liga/desliga gates no builder com execucao em andamento.
  /// Null quando a API esta indisponivel ou o workflow nao existe.</summary>
  IReadOnlyList<WorkflowGateInfo>? GetWorkflowGates(string workflowName);

  /// <summary>Catalogo de workflows ativos (name -> title) via GET /api/workflows
  /// (RIC-110). So inclui workflows com titulo de catalogo. NUNCA e null: falha vem
  /// com o motivo em <see cref="WorkflowCatalogResult.Failure"/> (RIC-180) para o
  /// gate distinguir "catalogo vazio" de "nao consegui ler o catalogo".</summary>
  WorkflowCatalogResult GetWorkflowCatalog();

  /// <summary>Contexto de bootstrap da sessao (GET /api/users/me/session-context,
  /// RIC-236) em UMA chamada: usuario, squads, projetos, projeto ativo, subprojetos com
  /// caminho local e workflows do projeto. NUNCA e null — a falha vem com o motivo em
  /// <see cref="SessionContextResult.Failure"/>, para o hook dizer o que houve em vez de
  /// injetar um contexto vazio que passa por verdade.</summary>
  SessionContextResult GetSessionContext();

  /// <summary>Workspace do usuario no projeto ativo (GET /api/users/me/workspace,
  /// RIC-219). Usado APENAS pelo subcomando <c>sync-workspace</c>, que materializa o
  /// caminho em ~/.peoplebudget — os hooks em si nunca chamam isto, porque guardrail
  /// nao pode depender de rede. Null em qualquer falha.</summary>
  WorkspaceInfo? GetMyWorkspace();
}
