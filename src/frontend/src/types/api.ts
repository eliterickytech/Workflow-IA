// Tipos espelhando os DTOs do backend (PeopleBudget.Orchestrator.Application.DTOs).
// JSON do ASP.NET Core serializa em camelCase por padrao.

export interface UserRoleRefDto {
  id: string
  name: string
  /** Slug estavel usado para RBAC (ex.: 'administrador', 'desenvolvedor', 'qa'). */
  code: string
  color?: string | null
  icon?: string | null
  /** Perfil efetivo da role (RIC-107): campo associado na tela Funcoes com
   * fallback no code. Null = sem perfil (piso minimo). */
  profile?: string | null
}

export interface UserSquadRefDto {
  id: string
  name: string
  slug: string
}

/** Um processo (grupo de arquivos) da Sincronizacao do Ambiente (RIC-197). */
export interface SyncProcessDto {
  driftCount?: number | null
  key: string
  displayName: string
  toolTip: string
  status: string
  contentHash?: string | null
  /** Arquivos que o processo grava — a quantidade alimenta o contador N de M. */
  targetPaths: string[]
  error?: string | null
  updatedAt: string
}

export interface SyncStateDto {
  catalogError?: string | null
  catalog?: import('../hooks/useCatalogSync').CatalogSyncStatus | null
  projectId: string
  updatedAt?: string | null
  allCompleted: boolean
  processes: SyncProcessDto[]
}

/** Evento `SyncProgress` do EnvironmentSyncHub: item corrente + N de M do grupo. */
export interface SyncProgressEvent {
  processKey: string
  status: string
  itemIndex: number
  itemTotal: number
  currentItem?: string | null
  error?: string | null
}

export interface UserDto {
  id: string
  email: string
  displayName: string
  /** Funcoes do usuario (referencia por id ao catalogo roles). */
  roles: UserRoleRefDto[]
  /** Equipes do usuario (referencia por id ao catalogo squads). */
  squads: UserSquadRefDto[]
  isActive: boolean
  /** Pendente de liberacao pelo Admin: enquanto true, o usuario nao pode ser
   * usado (login bloqueado). Ao ser liberado, recebe e-mail para definir a senha. */
  isPendingRelease: boolean
  createdAt: string
  lastLoginAt?: string | null
  /** Onboarding incompleto (wizard RIC-17): tracker e/ou repositorio ainda nao
   * configurados. Sinaliza a pendencia sem travar o login. */
  needsConfiguration?: boolean
  /** Perfil canonico resolve para Administrador (RIC-186). O modo admin da UI
   * deriva daqui (ou de isGlobalAdmin), sem comparar codes de role no cliente. */
  isAdministrator?: boolean
  /** Contrato de permissoes servido pela API (RIC-186): areas efetivas do perfil.
   * null/ausente = perfil NAO restrito (ve todas as areas). Menu e guard de rota
   * derivam daqui — a matriz nao e mais duplicada no cliente. */
  allowedAreas?: string[] | null
  /** Projeto do vinculo exibido: o projeto das equipes do usuario. */
  projectId?: string | null
  /** Administrador Global (RIC-97): unico perfil que pode editar/excluir blocos
   * do template compartilhado (projectId null) dos agentes. */
  isGlobalAdmin?: boolean
  /** LLMs liberadas ao usuario no projeto ativo (RIC-149). */
  llmProviderIds?: string[] | null
  /** LLM default do usuario (nivel pessoa). */
  defaultLlmProviderId?: string | null
}

export interface LoginResponse {
  token: string
  expiresInSeconds: number
  user: UserDto
}

/** Config leve do app para o cabecalho (RIC-93): ambiente do backend + projeto ativo. */
export interface AppConfigDto {
  /** Nome cru do ambiente (ASPNETCORE_ENVIRONMENT): Development | Homolog | Production. */
  environment: string
  /** Nome do projeto ativo do usuario logado. */
  projectName?: string | null
}

// ---- Configuracao pessoal (wizard de onboarding — RIC-17) -------------------
// O PAT NUNCA vem em claro: o GET expoe apenas patConfigured + patLast4.

export interface SubProjectPathDto {
  subProjectId?: string | null
  path: string
  isActive: boolean
  /**
   * Repositorio CENTRALIZADOR de IA — onde `.ai/` e `data/` moram de verdade. No maximo um
   * por vinculo (RIC-235).
   *
   * Sem esta marca o agente adivinhava: em 10/08/2026 um ProductOwner procurou as pastas pelo
   * disco e acabou escrevendo (e removendo arquivos) em `hr-peoplebudget-instructions`, fora
   * do escopo da execucao.
   */
  isDefaultForAI?: boolean
}

export interface TrackerSettingsDto {
  provider: string // jira | azuredevops | linear
  user: string
  host?: string | null
  organization?: string | null
  project?: string | null
  patConfigured: boolean
  patLast4?: string | null
}

export interface RepositorySettingsDto {
  provider: string // bitbucket | github | azuredevops
  user: string
  host?: string | null
  organization?: string | null
  patConfigured: boolean
  patLast4?: string | null
}

/** Catalogo de provedor LLM (llm_providers) para os tiles da UI. */
export interface LlmProviderDto {
  id: string
  name: string
  displayName: string
  icon?: string | null
  color?: string | null
  models: LlmModelDto[]
}

/** Modelo do catalogo do provider (RIC-215). `isEnabled` controla se pode ser
 *  escolhido; `isDefault` marca o que a execucao usa quando ninguem escolhe —
 *  e sempre exatamente um entre os habilitados. */
export interface LlmModelDto {
  id: string
  name: string
  displayName: string
  isEnabled: boolean
  isDefault: boolean
  maxTokens?: number | null
  inputCostPer1MUsd?: number | null
  outputCostPer1MUsd?: number | null
}

/** Estado desejado de um modelo ao salvar o catalogo. O conjunto SUBSTITUI o
 *  catalogo do provider: modelo ausente da lista e removido. */
export interface LlmModelInput {
  name: string
  displayName?: string | null
  isEnabled: boolean
  isDefault: boolean
  maxTokens?: number | null
  inputCostPer1MUsd?: number | null
  outputCostPer1MUsd?: number | null
}

/**
 * Prontidao de um provider para o usuario atual (RIC-117). Dois metodos
 * independentes: apiKeyReady (token cifrado) e a dupla cliInstalled/
 * cliAuthenticated (sessao da CLI no host).
 * cliAuthenticated e TRI-STATE: true = pronto, false = verificado nao pronto,
 * null/undefined = nao verificavel (ex.: copilot no credential store) — que
 * NAO deve bloquear.
 */
export type LlmChannel = 'None' | 'ApiKey' | 'Cli'

export interface LlmProviderReadinessDto {
  executionChannels?: Array<{ channel: 'Local' | 'Remote' | 'Api'; ready: boolean; configured: boolean; authentication: string; executor?: string | null; capabilities: string[]; detail: string }> | null
  providerId: string
  name: string
  displayName: string
  cliTool?: string | null
  apiKeyReady: boolean
  cliInstalled: boolean
  cliAuthenticated?: boolean | null
  cliDetail?: string | null
  /** Canal resultante pela regra unica do backend: apiKey tem precedencia; senao CLI
   * instalada+autenticada; senao None. Usar para rotear/habilitar sem reimplementar. */
  channel: LlmChannel
}

/**
 * Linha da tela "Provedores LLM" (Config Pessoal). CARREGA do banco (snapshot em
 * users.projects[].llmProviders[]); o backend sonda a CLI so na 1a vez
 * (updatedAt null) ou no re-teste do slider. installed/authenticated alimentam
 * as bolinhas verde/vermelha da grid.
 */
export interface LlmProviderCliStatusDto {
  preferredChannel?: 'api' | 'cli' | null
  providerId: string
  name: string
  displayName: string
  icon?: string | null
  color?: string | null
  cliTool?: string | null
  installed: boolean
  authenticated?: boolean | null
  resolvedPath?: string | null
  detail?: string | null
  updatedAt?: string | null
  isDefault: boolean
  hasApiToken: boolean
  cliPrerequisiteKey?: string | null
}

/** Estado de configuracao de um provedor LLM para o usuario (sem token em claro). */
export interface LlmProviderSettingDto {
  preferredChannel?: 'api' | 'cli' | null
  llmProviderId: string
  configured: boolean
}

/** Credencial MCP do usuario para um servidor (sem token em claro) — RIC-62/D2. */
export interface McpServerSettingDto {
  mcpServerId: string
  configured: boolean
  tokenLast4?: string | null
  expiresAt?: string | null
}

/** Situacao do token de um MCP: configured | expiring (vence em ate 7 dias) | expired |
 *  fallback (usa a credencial da integracao declarada) | missing. */
export type McpCredentialStatus = 'configured' | 'expiring' | 'expired' | 'fallback' | 'missing'

/** Linha de Configuracao pessoal > MCPs: MCP ativo no projeto que pede token do usuario.
 *  O token nunca volta em claro. */
export interface McpCredentialDto {
  mcpServerId: string
  name: string
  status: McpCredentialStatus
  configured: boolean
  tokenLast4?: string | null
  expiresAt?: string | null
  helpUrl?: string | null
  fallbackIntegration?: string | null
  fallbackConfigured: boolean
}

export interface UserSettingsDto {
  subProjectPaths: SubProjectPathDto[]
  tracker?: TrackerSettingsDto | null
  repository?: RepositorySettingsDto | null
  llmProviders: LlmProviderSettingDto[]
  mcpServers: McpServerSettingDto[]
  /** Provider LLM "ligado" (default single-select da pessoa); null = nenhum. RIC-139. */
  defaultLlmProviderId?: string | null
}

export interface SubProjectPathInput {
  subProjectId?: string | null
  path: string
  isActive?: boolean
}

export interface TrackerSettingsInput {
  provider: string
  user: string
  host?: string | null
  organization?: string | null
  project?: string | null
  /** PAT em claro. Vazio/omitido = manter o ja configurado. */
  pat?: string | null
}

export interface RepositorySettingsInput {
  provider: string
  user: string
  host?: string | null
  organization?: string | null
  pat?: string | null
}

/** Entrada de provedor LLM. apiToken em claro; vazio/omitido = manter o ja
 *  configurado. Providers nao enviados ficam como estao (merge por provider). */
export interface LlmProviderSettingInput {
  preferredChannel?: 'api' | 'cli'
  llmProviderId: string
  apiToken?: string | null
  /** true remove o token deste provedor. */
  remove?: boolean
  /** true garante o provider no perfil mesmo sem token (ref CLI-only). */
  ensure?: boolean
}

/** Entrada de credencial MCP do usuario. apiToken em claro; vazio/omitido =
 *  manter o ja configurado. Servers nao enviados ficam como estao (merge). */
export interface McpServerSettingInput {
  mcpServerId: string
  apiToken?: string | null
  /** true remove a credencial deste servidor. */
  remove?: boolean
  /** Validade do token (yyyy-mm-dd). */
  expiresAt?: string | null
  /** true grava expiresAt (null limpa) mesmo sem token novo. */
  setExpiresAt?: boolean
}

export interface UpdateUserSettingsRequest {
  /** Lista (mesmo vazia) SUBSTITUI a atual; omitir mantem. */
  subProjectPaths?: SubProjectPathInput[]
  tracker?: TrackerSettingsInput
  repository?: RepositorySettingsInput
  llmProviders?: LlmProviderSettingInput[]
  mcpServers?: McpServerSettingInput[]
}

export interface TestConnectionRequest {
  kind: 'tracker' | 'repository'
  provider: string
  user: string
  host?: string | null
  organization?: string | null
  project?: string | null
  /** PAT em claro; vazio = usar o ja configurado (decifrado no backend). */
  pat?: string | null
}

export interface TestConnectionResult {
  ok: boolean
  message: string
}

// ---- Pergunte para IA (Q&A sobre a base de conhecimento / RAG) — RIC-20 ----
export interface AskKnowledgeRequest {
  question: string
  /** Lane/escopo: Documentation, Code, Memory, SolutionPattern, Playbook ou "all". */
  mode?: string | null
  /** Estilo das respostas no modo `compare` (direct, details, guide). */
  style?: string | null
}

export interface KnowledgeSourceDto {
  title: string
  source: string
  snippet: string
  lane: string
  score: number
}

/**
 * Consulta EXECUTADA no modo `database` — alimenta o "Veja a consulta".
 * Vem so nesse modo: em resposta de RAG nao existe query, o equivalente sao as fontes.
 */
export interface KnowledgeQueryDto {
  database: string
  collection: string
  operation: string
  filterJson?: string | null
  /** Consulta em formato mongosh, copiavel para conferencia no Studio 3T. */
  mongoShell: string
  /** Resultado em uma palavra ("19", "3 documento(s)", "erro"). */
  outcome: string
  projectionJson?: string | null
  sortJson?: string | null
  limit?: number | null
  /** Mapa coluna -> (valor -> rotulo) aplicado na resposta, quando o campo e um enum. */
  translations?: Record<string, Record<string, string>> | null
}

/** Rota do modo `database` (RIC-229). Ausente nos demais modos. */
export type KnowledgeAnswerKind = 'Query' | 'Script' | 'Extraction'

/**
 * O que a conferencia apurou antes de o script ser entregue.
 *
 * `affectedCount` e o campo que decide se o usuario pode descomentar o passo de
 * execucao: e quantos documentos o filtro alcanca.
 */
export interface KnowledgeValidationDto {
  operation: string
  passed: boolean
  affectedCount?: number | null
  sample?: Record<string, string>[] | null
  elapsedMs: number
  rejectionReason?: string | null
  alternative?: string | null
}

export interface AskKnowledgeResponse {
  generationChannel?: 'ApiKey' | 'Cli' | 'Mixed' | 'None' | null
  /** false = nao houve contexto suficiente (estado "sem resposta", sem alucinar).
   *  No modo `database`, false tambem significa que o agente esta PERGUNTANDO. */
  hasAnswer: boolean
  answer?: string | null
  sources: KnowledgeSourceDto[]
  mode: string
  /** So no modo `database`. Vazio quando o agente perguntou em vez de consultar. */
  queries?: KnowledgeQueryDto[] | null
  /** Id da troca gravada no historico — habilita o apagar. Nulo se a gravacao falhou. */
  id?: string | null
  /** Rota seguida no modo `database`. Sem valor = rota de dado. */
  kind?: KnowledgeAnswerKind | null
  /** Script mongosh completo, nas rotas Script e Extraction. */
  script?: string | null
  /** Prova da conferencia do script. */
  validation?: KnowledgeValidationDto | null
  /** Comparativo Vetorial x BM25, so no modo `compare`. */
  comparison?: KnowledgeComparisonDto | null
}

/** Status de um lado do comparativo. `indisponivel` vem com o motivo (ex.: sem chave de embedding). */
export type KnowledgeComparisonStatus = 'ok' | 'sem-resultado' | 'indisponivel'

/** Voto "Qual respondeu melhor?". */
export type KnowledgeComparisonWinner = 'vector' | 'bm25' | 'tie' | 'none'

export interface KnowledgeComparisonSideDto {
  method: 'vector' | 'bm25'
  status: KnowledgeComparisonStatus
  reason?: string | null
  /** Tempo da recuperacao (no vetorial inclui gerar o embedding da pergunta). */
  elapsedMs: number
  generationMs: number
  answer?: string | null
  sources: KnowledgeSourceDto[]
}

export interface KnowledgeComparisonMetricsDto {
  commonSources: number
  /** Intersecao sobre uniao das fontes (0 a 1). */
  jaccard: number
  vectorTopRankInBm25?: number | null
  bm25TopRankInVector?: number | null
}

export interface KnowledgeComparisonDto {
  vector: KnowledgeComparisonSideDto
  bm25: KnowledgeComparisonSideDto
  metrics: KnowledgeComparisonMetricsDto
  vote?: KnowledgeComparisonWinner | null
}

export interface KnowledgeComparisonScoreDto {
  totalComparisons: number
  voted: number
  vectorWins: number
  bm25Wins: number
  ties: number
  none: number
  vectorWinPct: number
  bm25WinPct: number
  tiePct: number
  nonePct: number
  avgVectorMs?: number | null
  avgBm25Ms?: number | null
}

/** Metricas de um metodo no conjunto de referencia. Nulas quando o metodo ficou indisponivel. */
export interface RetrievalEvalMethodSummary {
  method: 'vector' | 'bm25'
  status: 'ok' | 'indisponivel'
  reason?: string | null
  evaluated: number
  unavailable: number
  hitAt1?: number | null
  hitAt3?: number | null
  hitAt5?: number | null
  mrr?: number | null
  avgMs?: number | null
  /** Perguntas que este metodo acertou e o outro nao. */
  exclusiveWins?: number | null
}

/** Rodada do comparativo Vetorial x BM25 no conjunto de referencia (golden set). */
export interface RetrievalEvalComparison {
  runId: string
  runAt: string
  topK: number
  questions: number
  vector: RetrievalEvalMethodSummary
  bm25: RetrievalEvalMethodSummary
}

/** Placar do comparativo no projeto ativo: o do usuario e o geral. */
export interface KnowledgeComparisonSummaryDto {
  mine: KnowledgeComparisonScoreDto
  project: KnowledgeComparisonScoreDto
}

/** Uma troca do historico do "Pergunte para IA" (RIC-229). */
export interface KnowledgeQaMessage {
  generationChannel?: 'ApiKey' | 'Cli' | 'Mixed' | 'None' | null
  id: string
  mode: string
  question: string
  answer?: string | null
  hasAnswer: boolean
  elapsedMs: number
  createdAt: string
  queries: KnowledgeQueryDto[]
  /** Rota seguida, quando a troca foi do modo `database`. */
  kind?: KnowledgeAnswerKind | null
  /** Script entregue, inteiro — o historico reabre pronto para copiar. */
  script?: string | null
  /** Comparativo inteiro (respostas, fontes e voto) no modo `compare`. */
  comparison?: KnowledgeComparisonDto | null
}

/** Auto-cadastro publico ("Solicitar acesso"). Cria a pessoa inativa, sem senha.
 * So coleta nome + e-mail; squad e role sao atribuidas pelo admin na ativacao. */
export interface RequestAccessRequest {
  email: string
  displayName: string
}

export interface RequestAccessResult {
  email: string
  displayName: string
}

/** Info do token de primeiro acesso (tela "Definir senha"). */
export interface PasswordSetupInfoDto {
  email: string
  displayName: string
}

/** Definir a senha no primeiro acesso via token do e-mail. */
export interface SetPasswordRequest {
  token: string
  password: string
}

export interface PagedResult<T> {
  items: T[]
  total: number
  page: number
  pageSize: number
  totalPages: number
}

/** Evento da trilha de auditoria retornado pelo servidor. */
export interface AuditLogDto {
  id: string
  action: string
  actorUserId: string
  actorEmail: string
  targetUserId?: string | null
  targetEmail?: string | null
  timestamp: string
  details: Record<string, string>
  ipAddress?: string | null
  userAgent?: string | null
  channel?: string | null
  category?: string | null
  result?: string | null
  request?: string | null
  response?: string | null
  prompt?: string | null
  output?: string | null
  error?: string | null
  method?: string | null
  path?: string | null
  routeTemplate?: string | null
  queryString?: string | null
  statusCode?: number | null
  durationMs?: number | null
  actorRoles?: string[] | null
  targetType?: string | null
  targetId?: string | null
  targetLabel?: string | null
  originExecutionId?: string | null
  originIssueKey?: string | null
  originIssueTitle?: string | null
}

/** KPIs da tela de atividades — contagem por situacao sobre o conjunto inteiro
 * que casa com os filtros, independente da paginacao (GET /api/activities/summary). */
export interface ActivitiesSummaryDto {
  total: number
  pending: number
  running: number
  completed: number
  failed: number
  inactive: number
}

/** Categoria semantica da notificacao (sino) — guia icone/cor no frontend. */
export type NotificationCategory = 'Info' | 'Success' | 'Warning' | 'Error'

export interface NotificationDto {
  id: string
  projectId: string
  userId: string
  title: string
  content: string
  category: NotificationCategory
  isRead: boolean
  createdAt: string
  updatedAt: string
  /** Rota do Portal para onde o clique leva (RIC-280). Nulo = clicar so marca como lida. */
  actionRoute?: string | null
}

/** Resposta do sino (GET /api/notifications): pagina + total de nao lidas (badge). */
export interface NotificationsSummaryDto {
  items: NotificationDto[]
  total: number
  unreadCount: number
  page: number
  pageSize: number
}

export interface ExecutionSummaryDto {
  id: string
  activityId?: string | null
  activityName?: string | null
  /** Chave da ISSUE (ex.: DRHOPERACAO-691), separada do activityName ("CHAVE - Titulo"). */
  issue?: string | null
  /** Titulo da ISSUE, separado do activityName. */
  issueTitle?: string | null
  /** Nome de quem disparou. Vem da listagem; o evento de tempo real chega sem ele. */
  ownerName?: string | null
  /** Squad(s) do dono no projeto da execucao. Mesma regra de ownerName. */
  ownerSquad?: string | null
  workflowName?: string | null
  status: ExecutionStatus
  startedAt: string
  completedAt?: string | null
  duration: string
  currentStepAgentId?: string | null
  currentStepOrder?: number | null
  stepsDone: number
  stepsTotal: number
  totalTokens: number
  totalCostUsd: number
  ownerUserId?: string | null
  statusId?: string | null
  statusName?: string | null
  projectId?: string | null
  projectName?: string | null
  /** Aguardando vaga na fila do worker: enfileirada e ainda sem dono (RIC-119). */
  isQueued?: boolean
}

export type ExecutionStatus =
  | 'Pending'
  | 'Running'
  | 'Completed'
  | 'Failed'
  | 'Cancelled'
  | 'AwaitingApproval'
  | 'Rejected'

export interface ExecutionStepRunDto {
  /** Mesma chave que o backend grava (`_id` do stepRun). */
  id: string
  /** FK -> agents._id como string Guid, ou null se nao resolveu. */
  agentId?: string | null
  /** Nome canonico do agente (PascalCase). Sempre presente. */
  agentName: string
  stepOrder: number
  startedAt: string
  endedAt?: string | null
  durationSeconds?: number | null
  retries: number
  outputSummary?: string | null
  lastRetryReason?: string | null
  tokensUsed: number
  costUsd: number
  /** Custo informado pela CLI (RIC-271). false = nao reportado, gravado como zero;
   *  null/ausente = registro antigo ou vindo da API de tracking. */
  costReported?: boolean | null
  /** Tokens estimados pelo tamanho do texto, nao medidos. A tela mostra "~N". */
  tokensEstimated?: boolean
  /** A CLI nao expoe consumo: tokensUsed vem 0, mas significa DESCONHECIDO. */
  tokensNotMeasured?: boolean
  /** Origem do consumo (ex.: "claude-transcript", "cli:claude", "api:openai", "estimativa"). */
  usageSource?: string | null
  inputTokens?: number | null
  outputTokens?: number | null
  cacheReadTokens?: number | null
  cacheWriteTokens?: number | null
  subProjectId?: string | null
  subProjectName?: string | null
  /** Modo de execucao do step: Cli, Maf, Chat. Null = registro antigo. */
  executionMode?: 'Cli' | 'Maf' | 'Chat' | null
  /** Falha do step (RIC-132, F-01): true quando o step estava aberto quando a
   *  execucao falhou. A timeline pinta falha em vez de "Concluida". */
  failed?: boolean
  /** Etapa que o fluxo nao percorreu por causa de uma rota (RIC-227). Nem concluida,
   *  nem falha: nada rodou. O motivo do desvio vem em outputSummary. */
  isSkipped?: boolean
  /** Turno dentro de um step de mesa redonda (RIC-254). Null/ausente nos steps comuns.
   *  A timeline agrupa por stepOrder e ordena os turnos por este campo. */
  turnIndex?: number | null
}

export interface ExecutionStepDto {
  stepId: string
  agentId: string
  agentName: string
  stepOrder: number
  tokensUsed: number
  costUsd: number
  output?: string | null
  completedAt?: string | null
  /** Veredito emitido pelo step (RIC-127/131): Delivered/Adjust/Blocked. */
  verdict?: string | null
  /** Campos estruturados que o step emitiu (RIC-124/125), base do roteamento. */
  fields?: Record<string, string[]> | null
  /** Feedback recebido na entrada (motivo da aresta de retorno/falha). */
  feedback?: string | null
  /** O que aconteceu no step (RIC-227): trabalho de agente ou passagem estrutural do grafo. */
  kind?: 'AgentRun' | 'RoutingDecision' | 'Convergence' | null
  /** Falso quando nenhum agente foi executado neste step. */
  ranAgent?: boolean | null
}

export interface ExecutionWorkspaceDto {
  subProjectId?: string | null
  subProjectName?: string | null
  rootPath?: string | null
  sourceRepositoryPath?: string | null
  repositoryPath?: string | null
  workingBranch?: string | null
  artifactsPath?: string | null
  logsPath?: string | null
}

/** Anomalia de fluxo detectada durante a execucao (RIC-227). Nao e falha: a execucao
 *  segue, mas o operador precisa ver antes de aprovar o proximo gate. */
export interface ExecutionHealthWarningDto {
  code: string
  target: string
  message: string
  detectedAt: string
}

export interface ExecutionActionDto {
  actionId: string
  actionType: string
  target: string
  status: string
  output?: string | null
  error?: string | null
  startedAt: string
  completedAt: string
}

export interface ExecutionArtifactDto {
  artifactId: string
  name: string
  path: string
  artifactType: string
  createdAt: string
}

/** Rota fotografada no plano da execucao (RIC-131). Espelha WorkflowStepRouteDto. */
export interface ExecutionPlannedRouteDto {
  field?: string | null
  operator: string
  value?: string | null
  targetStepId: string
  isDefault: boolean
  verdict?: string | null
  maxIterations: number
}

export interface ExecutionPlannedStepDto {
  order: number
  agentName: string
  requiresApproval: boolean
  stepType?: string | null
  /** RIC-131: topologia fotografada. StepId casa com loopIterations.fromStepId/toStepId. */
  stepId?: string | null
  conditionalField?: string | null
  nextStepIdOnFailure?: string | null
  joinPolicy?: string | null
  routes?: ExecutionPlannedRouteDto[] | null
}

/** Travessia por aresta (RIC-131). count > 1 numa aresta de retorno = loop. */
export interface ExecutionLoopIterationDto {
  fromStepId?: string | null
  toStepId: string
  count: number
}

/** Tipo de item do checklist obrigatorio da execucao. */
export type ExecutionChecklistItemKind =
  | 'Branch' | 'Criterion' | 'Step' | 'Task' | 'AwaitingSteps' | 'PullRequest' | 'TrackerComment'

/** Item do checklist obrigatorio (GET /api/executions/{id}/checklist). Quem marca e o agente
 *  (checklist_check) ou o sistema (gate de entrega, fim do workflow); a tela so le. */
export interface ExecutionChecklistItemDto {
  id: string
  kind: ExecutionChecklistItemKind
  isFixed: boolean
  title: string
  order: number
  checked: boolean
  checkedAt?: string | null
  checkedBy?: string | null
  evidence?: string | null
  inApprovedScope?: boolean
  criterionId?: string | null
  status?: 'Pending' | 'Succeeded' | 'Failed'
}

/** Checklist obrigatorio da execucao: branch, criterios de aceite (ou passos do agente), PR e
 *  resumo na ISSUE. A atividade so conclui com todos os itens marcados. */
export interface ExecutionChecklistDto {
  executionId: string
  issue: string
  criteriaSource: 'Unresolved' | 'Issue' | 'AgentSteps'
  isComplete: boolean
  pendingCount: number
  updatedAt: string
  items: ExecutionChecklistItemDto[]
  stages?: StageChecklistDto[] | null
  stagePolicyVersion?: number
  acceptanceScope?: { id: string; approvedCriterionIds?: string[] | null; approvedBy?: string | null; approvedAt?: string | null } | null
}

export interface StageChecklistDto {
  stepOrder: number
  agentName: string
  stepRunId?: string | null
  checkedCount: number
  developmentItems?: ExecutionChecklistItemDto[] | null
  planPath?: string | null
  repositoryName?: string | null
  planRegistered?: boolean
  acceptanceScope?: ExecutionChecklistDto['acceptanceScope']
  items: { id: string; title: string; checked: boolean; evidence?: string | null;
    checkedAt?: string | null; notApplicable: boolean; systemOnly: boolean;
    status?: 'Pending' | 'Succeeded' | 'Failed' }[]
}

export interface ExecutionDto {
  id: string
  workflowId: string
  issue?: string | null
  workflowName?: string | null
  sprint?: string | null
  activity?: string | null
  status: ExecutionStatus
  context: string
  projects: string[]
  workspace?: ExecutionWorkspaceDto | null
  steps: ExecutionStepDto[]
  stepRuns: ExecutionStepRunDto[]
  actions?: ExecutionActionDto[]
  artifacts?: ExecutionArtifactDto[]
  plannedSteps?: ExecutionPlannedStepDto[] | null
  totalTokens: number
  totalCostUsd: number
  startedAt: string
  completedAt?: string | null
  duration: string
  finalVerdict?: string | null
  failureReason?: string | null
  approvalFeedback?: string | null
  projectName?: string | null
  /** Arestas do grafo percorridas nesta execucao (RIC-131). */
  loopIterations?: ExecutionLoopIterationDto[] | null
  /** Aguardando vaga na fila do worker: enfileirada e ainda sem dono (RIC-119). */
  isQueued?: boolean
  /** Anomalias do fluxo detectadas durante a conducao (RIC-227). */
  healthWarnings?: ExecutionHealthWarningDto[] | null
}

export interface WorkflowSummaryDto {
  id: string
  name: string
  isActive: boolean
  /** Chave estavel do catalogo (ex.: basic, harness). */
  catalogKey?: string | null
}

export type WorkflowStepType = 'Normal' | 'GroupChat' | 'ConditionalRoute' | 'Join'

/** Operadores de rota (RIC-125). Valor de campo e sempre lista: Contains = a
 * lista tem o valor; Equals = a lista e exatamente o valor. */
export const ROUTE_OPERATORS = [
  'Equals', 'NotEquals', 'Contains', 'NotContains', 'Exists', 'NotExists',
  'GreaterThanOrEqual', 'GreaterThan', 'LessThanOrEqual', 'LessThan',
] as const
export type RouteOperator = (typeof ROUTE_OPERATORS)[number]

/** Vocabulario de fronteira do veredito (RIC-127); o backend tambem aceita os
 * nomes do enum (Delivered/Adjust/Blocked). */
export const STEP_VERDICTS = ['ENTREGUE', 'AJUSTAR', 'BLOQUEADO'] as const
export type StepVerdict = (typeof STEP_VERDICTS)[number]

/** Politica de convergencia do Join (RIC-126). */
export const JOIN_POLICIES = ['AllOf', 'AnyOf'] as const
export type JoinPolicy = (typeof JOIN_POLICIES)[number]

export const WORKFLOW_TYPE_FULLGRAPH = 5
export const WORKFLOW_CONTEXT_GENERAL = 5

/** Aresta condicional de saida de um step (RIC-125/127). Substitui o lado do
 * SUCESSO; a aresta de falha tecnica continua em nextStepIdOnFailure. */
export interface WorkflowStepRouteDto {
  field?: string | null
  operator: string
  value?: string | null
  targetStepId: string
  isDefault?: boolean
  /** Quando preenchido, a rota casa por veredito (loop de qualidade), nao por campo. */
  verdict?: string | null
  /** Teto de travessias numa rota de retorno; ao estourar, escala p/ gate. */
  maxIterations?: number
}

export interface WorkflowStepDto {
  id: string
  agentId: string
  agentName: string
  order: number
  requiresApproval: boolean
  timeoutMinutes: number
  stepType?: string | null
  conditionalField?: string | null
  /** Aresta por WorkflowStepId. Null em success = proximo por order (linear implicito). */
  nextStepIdOnSuccess?: string | null
  /** Null em failure = terminal. */
  nextStepIdOnFailure?: string | null
  maxRetries: number
  outputArtifactPath?: string | null
  /** Rotas n-arias (RIC-125). Havendo rotas, elas decidem e nextStepIdOnSuccess e ignorado. */
  routes?: WorkflowStepRouteDto[] | null
  /** So em step Join (RIC-126): AllOf | AnyOf. */
  joinPolicy?: string | null
}

export interface WorkflowDto {
  id: string
  name: string
  description: string
  type: number
  context: number
  requiresApproval: boolean
  useRAG: boolean
  enableCheckpoints: boolean
  isActive: boolean
  version: string
  createdAt: string
  createdBy: string
  steps: WorkflowStepDto[]
}

export interface CreateWorkflowStepPayload {
  agentId: string
  agentName?: string | null
  order: number
  requiresApproval: boolean
  timeoutMinutes: number
  stepType?: string | null
  conditionalField?: string | null
  maxRetries?: number
  outputArtifactPath?: string | null
}

export interface CreateWorkflowPayload {
  name: string
  description: string
  type: number
  context: number
  useRAG: boolean
  enableCheckpoints: boolean
  steps?: CreateWorkflowStepPayload[] | null
}

export interface UpdateWorkflowPayload {
  name: string
  description: string
  useRAG: boolean
  enableCheckpoints: boolean
}

/** Save-graph atomico: substitui steps + arestas. Ids de step gerados no cliente. */
export interface GraphStepPayload {
  id: string
  agentId: string
  agentName?: string | null
  order: number
  stepType?: string | null
  requiresApproval: boolean
  timeoutMinutes: number
  maxRetries: number
  conditionalField?: string | null
  outputArtifactPath?: string | null
  nextStepIdOnSuccess?: string | null
  nextStepIdOnFailure?: string | null
  routes?: WorkflowStepRouteDto[] | null
  joinPolicy?: string | null
}

export interface SaveWorkflowGraphPayload {
  steps: GraphStepPayload[]
}

export interface ActivityDto {
  id: string
  code: string
  title: string
  description: string
  sprint: string
  workflowId: string
  workflowName?: string | null
  projectId: string
  projectName?: string | null
  subProjectIds: string[]
  subProjectNames?: string[] | null
  isActive: boolean
  createdAt: string
  createdBy: string
  updatedAt?: string | null
  updatedBy?: string | null
  lastExecutionId?: string | null
  /** Nome do enum do status (ex.: "Completed"), resolvido a partir do id.
   *  Mantido para statusLabel/asStatus (mapeia o nome do enum -> rotulo/cor). */
  lastExecutionStatus?: string | null
  /** FK -> execution_statuses._id (CSUUID). Campo persistido na collection. */
  lastExecutionStatusId?: string | null
  lastExecutionStartedAt?: string | null
  lastExecutionCompletedAt?: string | null
  lastExecutedBy?: string | null
  /** Progresso da ultima execucao (steps concluidos / total). Null se sem execucao. */
  stepsDone?: number | null
  stepsTotal?: number | null
  /** Estimativa cru (story point). A interpretacao (pontos/horas/dias) vem da
   *  EstimationRule. Obrigatorio > 0 no cadastro. */
  estimate?: number | null
  /** FK -> users._id (CSUUID). Usuario responsavel da atividade. */
  userId?: string | null
  /** FK -> squads._id (CSUUID). Equipe (squad) dona da atividade. */
  squadId?: string | null
  /** RIC-63: aviso de catalogos fora de sincronia no momento da criacao. Null
   *  quando sincronizado; nao impede a criacao (so avisa). */
  catalogSyncWarning?: string | null
  /** Quem executa a atividade: quem rodou a ultima execucao; sem execucao, o responsavel;
   *  sem responsavel, quem cadastrou. Preenchido pela listagem. */
  executorName?: string | null
  /** Consumo somado de todas as execucoes da atividade (Portal + harness). */
  totalTokens?: number
  totalCostUsd?: number
  /** Execucoes da atividade. 0 = sem execucao. */
  executionCount?: number
  /** false = pelo menos uma etapa sem custo reportado: o custo e um piso. */
  costReported?: boolean
  /** Etapas cuja CLI nao expoe consumo: os tokens delas sao desconhecidos. */
  tokensNotMeasuredSteps?: number
  /** Etapas com tokens estimados pelo tamanho do texto. */
  tokensEstimatedSteps?: number
}

// ---- MCP Servers (colecao mcp_servers) ------------------------------------
export interface McpServerToolDto {
  id: string
  name: string
  description: string
  /** Tool desabilitada nao vira AIFunction no resolve nem pode ser invocada. */
  isEnabled: boolean
}

export interface McpServerDto {
  id: string
  name: string
  transport: string
  serverUrl?: string | null
  command?: string | null
  args: string[]
  environment: Record<string, string>
  isActive: boolean
  /** RIC-189: 'Shared' (global) | 'ProjectSpecialist' (instancia por projeto) | 'Personal' (token de cada usuario). */
  category: string
  tools: McpServerToolDto[]
  /** Projeto dono (RIC-87). Null = catalogo compartilhado. */
  projectId?: string | null
  /** Escrita permitida ao usuario da sessao (RIC-191, CatalogWritePolicy). */
  canEdit?: boolean
  /** RIC-201: requisitos de aplicabilidade (`namespace:valor`, ex.: `tracker:jira`).
   *  Vazio = servidor universal. */
  requires?: string[]
  /** Como o servidor recebe o token do usuario. Null = nao pede token. */
  auth?: McpServerAuthDto | null
}

/** Entrega do token do usuario ao MCP. O token fica no cadastro de cada usuario. */
export interface McpServerAuthDto {
  /** 'none' | 'userToken' */
  mode: string
  /** Variavel lida pelo processo stdio (ex.: PERSONAL_ACCESS_TOKEN). */
  envVar?: string | null
  /** Cabecalho HTTP; vazio = Authorization. */
  header?: string | null
  /** Prefixo do cabecalho; null = Bearer, '' = so o token. */
  scheme?: string | null
  /** 'raw' | 'basicColonBase64' */
  encoding?: string | null
  /** Integracao cuja credencial serve sem token proprio (ex.: azure-devops). */
  fallbackIntegration?: string | null
  helpUrl?: string | null
}

export interface CreateMcpServerPayload {
  name: string
  transport: string
  serverUrl?: string | null
  command?: string | null
  /** write-only; null/vazio mantem a chave atual no update. */
  args?: string[]
  environment?: Record<string, string>
  /** RIC-189: null no update preserva a categoria atual. */
  category?: string | null
  /** RIC-201: null preserva os requisitos atuais; [] torna o servidor universal. */
  requires?: string[] | null
  /** Entrega do token do usuario; null preserva, mode 'none' remove. */
  auth?: McpServerAuthDto | null
}

export type UpdateMcpServerPayload = CreateMcpServerPayload

export interface AddMcpToolPayload {
  name: string
  description?: string | null
  isEnabled?: boolean
}

export interface SetMcpToolEnabledPayload {
  isEnabled: boolean
}

/** Issue do Jira para autopreencher a Nova Atividade (GET /api/jira/issue/{key}). */
export interface JiraIssueDto {
  key: string
  summary: string
  description?: string | null
  sprint?: string | null
  status?: string | null
  /** Story points da issue. Quando presente preenche o campo Estimativa. */
  storyPoints?: number | null
}

export interface UserProjectDto {
  projectId: string
  projectName: string
  projectSlug: string
  role: string
}

export interface ProjectDto {
  id: string
  name: string
  slug: string
  description: string
  isActive: boolean
  createdAt: string
  createdBy: string
  /** Rastreador do projeto (RIC-281): 'Jira' | 'AzureDevOps' | 'Linear'. Nulo = nao declarado. */
  tracker?: string | null
  /** Provedor de repositorio do projeto (RIC-281): 'Bitbucket' | 'GitHub' | 'AzureDevOps'. */
  repository?: string | null
}

/** Opcoes de rastreador do projeto (enum ETrackerProvider do backend). */
export const TRACKER_PROVIDERS = ['Jira', 'AzureDevOps', 'Linear'] as const

/** Opcoes de provedor de repositorio do projeto (enum ERepositoryProvider do backend). */
export const REPOSITORY_PROVIDERS = ['Bitbucket', 'GitHub', 'AzureDevOps'] as const

/** Navegador de pastas (GET /api/filesystem/browse) para o seletor de Pasta fisica. */
export interface DirectoryEntryDto {
  name: string
  path: string
  /** Caminho relativo ao repo de instrucoes (forward slashes), ex.: ../hr-peoplebudget-ui. */
  relativePath: string
}

export interface DirectoryListingDto {
  /** Raiz virtual navegavel ("Este computador" / lista de unidades). Sentinela '::drives::'. */
  root: string
  path: string
  relativePath: string
  /** Pasta-pai (null quando ja esta em "Este computador"). Da raiz de uma unidade sobe para '::drives::'. */
  parent: string | null
  entries: DirectoryEntryDto[]
}

/** Catalogo de tecnologias (collection `technologies`). Referenciado por SubProject. */
export interface TechnologyDto {
  id: string
  name: string
  description?: string | null
  /** Cor hex do chip (ex.: #3fa037). */
  color?: string | null
  /** Classe do icone Font Awesome solid (ex.: fa-database). */
  icon?: string | null
  isActive: boolean
  createdAt: string
  updatedAt?: string | null
}

/** Catalogo de funcoes/papeis (collection `roles`): Administrador, Desenvolvedor, Gestor, P.O. */
export interface RoleDto {
  id: string
  name: string
  /** Slug estavel usado para RBAC (derivado do nome, imutavel). */
  code: string
  description?: string | null
  color?: string | null
  icon?: string | null
  isActive: boolean
  createdAt: string
  updatedAt?: string | null
  /** Perfil de RBAC associado (RIC-107): code canonico ('administrador',
   * 'desenvolvedor', 'qa', 'product-owner', 'gestor', 'administrador-global').
   * Null = sem perfil — usuarios so com esta funcao ficam no piso minimo. */
  profile?: string | null
}

/** Instrucao de subprojeto (RIC-83). Agrupada por `category` na tela. */
export interface SubProjectInstructionDto {
  id: string
  category: string
  title: string
  content: string
  order: number
}

/** Diagrama de subprojeto (RIC-83). `format` costuma ser "mermaid". */
export interface SubProjectDiagramDto {
  id: string
  name: string
  content: string
  format: string
}

export interface SubProjectDto {
  /** Subprojeto assumido do projeto (RIC-218): e dele que sai o caminho quando nada e escolhido. */
  isDefault?: boolean
  id: string
  projectId: string
  name: string
  /** Nome de exibicao (backend retorna DisplayName). */
  displayName?: string | null
  slug: string
  description?: string
  /** FK -> technologies._id. Orienta o agente sobre a stack do subprojeto. */
  technologyId?: string | null
  /** Pasta fisica/relativa do subprojeto — onde o agente inicia o desenvolvimento. */
  repoPath?: string | null
  isActive: boolean
  createdAt?: string
  createdBy?: string
  /** Instrucoes que orientam o agente (RIC-83). */
  instructions?: SubProjectInstructionDto[]
  /** Diagramas do subprojeto (RIC-83). */
  diagrams?: SubProjectDiagramDto[]
  /** Escrita permitida ao usuario da sessao (RIC-191, CatalogWritePolicy). */
  canEdit?: boolean
}

export interface ExecutionGateDto {
  approvedCriterionIds?: string[] | null
  observedDecidedAt?: string | null
  clockSkewAdjusted?: boolean
  id: string
  executionId: string
  activityId?: string | null
  gateName: string
  status: 'Pending' | 'Decided' | 'Cancelled' | 'TimedOut'
  details?: string | null
  verdict?: string | null
  comment?: string | null
  requestedAt: string
  requestedBy?: string | null
  decidedAt?: string | null
  decidedBy?: string | null
  /** Ordem (normalizada, decimal) do step a que o gate pertence (RIC-131).
   * Ancora o gate no card/no do grafo em vez de uma lista separada. */
  stepOrder?: number | null
}

export interface UserSummary {
  id: string
  email: string
  displayName: string
  role: string
  isActive: boolean
}

export interface CatalogItemDto {
  id: string
  code: string
  name: string
  description: string
  order: number
  color: string
  enumValue: string
}

export interface DashboardKpis {
  running: number
  avgProgress: number
  costMonth: number
  prevMonthCostUsd: number
  tokensMonth: number
  avgTimeSeconds: number
  completed: number
  failed: number
  cancelled: number
}

export interface WorkflowCount {
  label: string
  count: number
}

export interface WorkflowCost {
  label: string
  value: number
}

export interface AgentMetric {
  agentId: string
  name: string
  value: number
}

export interface TimelinePoint {
  day: string
  count: number
  cost: number
}

export interface WorkflowTime {
  label: string
  avgSeconds: number
  stdSeconds: number
}

export interface WeekPoint {
  label: string
  day: string
  count: number
  cost: number
  prevCount: number
  prevCost: number
}

export interface WeeklyActivityDto {
  currentWeekStart: string
  previousWeekStart: string
  days: WeekPoint[]
}

export interface UserActivityCount {
  user: string
  previousMonth: number
  currentMonth: number
  displayName?: string | null
  email?: string | null
}

export interface RecentActivity {
  code: string
  title: string
  status: string
  createdAt: string
  createdBy: string
}

export interface ActivityDashboardDto {
  byUser: UserActivityCount[]
  recent: RecentActivity[]
}

// ---- Team dashboard (painel operacional do projeto ativo) ------------------
// Espelha PeopleBudget.Orchestrator.Application.DTOs.TeamDashboardDto.

export interface TeamKpis {
  teamRunning: number
  teamTesting: number
  teamCompleted: number
  userCompleted: number
}

export interface UserCompletedCount {
  userId: string
  count: number
  displayName?: string | null
  email?: string | null
}

export interface WeeklyUserSeries {
  userId: string
  label: string
  /** 7 contagens, de segunda (0) a domingo (6). */
  counts: number[]
}

export interface WeeklyByUser {
  weekStart: string
  series: WeeklyUserSeries[]
}

export interface TeamDashboardDto {
  from: string
  to: string
  kpis: TeamKpis
  byWorkflow: WorkflowCount[]
  completedByUser: UserCompletedCount[]
  weeklyCompletedByUser: WeeklyByUser
}

// ---- Tempo de desenvolvimento + detalhe da execucao (Painel Workflow) --------
// Espelham DevelopmentTimeDto e DashboardExecutionDetailDto do backend.

/**
 * Uma das ultimas execucoes do escopo do painel. `agentMs` = uniao dos intervalos dos
 * stepRuns (tempo de relogio com algum agente trabalhando); `hookMs` = soma das duracoes
 * dos hook_events da execucao. Os dois se sobrepoem: hooks disparam dentro das etapas.
 */
export interface DevelopmentTimeItem {
  executionId: string
  issue: string
  issueKey?: string | null
  issueTitle?: string | null
  workflowName?: string | null
  status: string
  startedAt: string
  agentMs: number
  hookMs: number
  hookCount: number
}

export interface DevelopmentTimeDto {
  items: DevelopmentTimeItem[]
}

export interface ExecutionHookUsage {
  hookName: string
  count: number
  totalMs: number
}

/** Drawer "Visualizar" da tabela ao vivo. `completedAt` nulo = em andamento. */
export interface DashboardExecutionDetailDto {
  executionId: string
  activityId?: string | null
  issue: string
  issueKey?: string | null
  issueTitle?: string | null
  workflowName?: string | null
  status: string
  startedAt: string
  completedAt?: string | null
  userId?: string | null
  userName?: string | null
  squad?: string | null
  agentMs: number
  hookTotalMs: number
  hookTotalCount: number
  hooks: ExecutionHookUsage[]
  /** Tokens somados das etapas (MAF ou sessao do harness via usage_tracker). */
  totalTokens?: number
  /** Custo somado das etapas, em USD. */
  totalCostUsd?: number
  /** False quando nenhuma etapa informou custo: a tela mostra "n/r". */
  costReported?: boolean
  /** Etapas registradas (stepRuns) da execucao. */
  stepCount?: number
  /** Etapas sem consumo exposto pela CLI (opcional: so quando o backend enviar). */
  tokensNotMeasuredSteps?: number
  /** Etapas com tokens estimados (opcional: so quando o backend enviar). */
  tokensEstimatedSteps?: number
}

export interface PromptTemplateDto {
  id: string
  name: string
  displayName: string
  content: string
  version: string
  description: string
  groupBy: string
  tooltip: string
  createdBy: string
  updatedBy: string | null
  isActive: boolean
  createdAt: string
  updatedAt: string
  /** Projeto dono (RIC-87). Null = catalogo compartilhado. */
  projectId?: string | null
  /** Escrita permitida ao usuario da sessao (RIC-191, CatalogWritePolicy). */
  canEdit?: boolean
}

/**
 * Modelo de um arquivo de bootstrap (RIC-280): AGENTS.md (generico, igual para todo projeto) ou
 * PROJECT.md (o catalogo do projeto, em .ai/<slug>/PROJECT.md). Compartilhado (projectId nulo) ou
 * sobrescrita de um projeto. As regras de marcador vem da API, que e quem as cobra.
 */
export interface BootstrapTemplateDto {
  projectId: string | null
  fileName: string
  template: string
  isOverride: boolean
  updatedAt: string
  requiredPlaceholders: string[]
  forbiddenPlaceholders: string[]
}

/** Arquivo de bootstrap renderizado de um projeto (RIC-280): AGENTS.md ou .ai/<slug>/PROJECT.md. */
export interface BootstrapDocumentDto {
  id: string
  projectId: string
  fileName: string
  version: string
  contentHash: string | null
  renderedContent: string | null
  updatedAt: string
}

export interface CreatePromptTemplatePayload {
  name: string
  content: string
  displayName?: string
  groupBy?: string
  description?: string
  tooltip?: string
  version?: string
}

export type UpdatePromptTemplatePayload = CreatePromptTemplatePayload

export interface RoiBreakdownDto {
  hoursEstimated: number
  hoursAiSpent: number
  hoursSaved: number
  hourCostUsd: number
  humanCostUsd: number
  aiCostUsd: number
  humanSupervisionCostUsd: number
  totalAiCostUsd: number
  netRoiUsd: number
}

export interface DashboardExecutive {
  roi: number
  throughput: number
  leadTimeHours: number
  costPerIssue: number
  adoption: { squad: string; count: number; pct: number }[]
  roiBreakdown: RoiBreakdownDto
}

export interface SquadDto {
  id: string
  name: string
  slug: string
  description?: string | null
  /** Projeto/empresa (tenant) da squad, escolhido no cadastro (padrao: projeto ativo). Nulo = global. */
  projectId?: string | null
  isActive: boolean
  createdAt: string
  updatedAt?: string | null
}

export interface RoiSettingsDto {
  hourlyRateUsd: number
  manualHoursPerWorkflow: Record<string, number>
  updatedAt: string
  updatedBy?: string | null
}

export interface DashboardMetricsDto {
  from: string
  to: string
  kpis: DashboardKpis
  byWorkflow: WorkflowCount[]
  costByWorkflow: WorkflowCost[]
  topCostAgents: AgentMetric[]
  topSlowAgents: AgentMetric[]
  avgCostAgents: AgentMetric[]
  activityTimeline: TimelinePoint[]
  timePerWorkflow: WorkflowTime[]
  executive: DashboardExecutive
}

// ---- Agents (colecao agents) ----------------------------------------------
// Espelha PeopleBudget.Orchestrator.Application.DTOs.AgentDtos.

/** Categoria/ordem de um blob markdown de instrucao (definition, guardrails…). */
export interface AgentInstructionDto {
  id: string
  category: string
  content: string
  order: number
  /** Projeto dono do bloco (RIC-97). Null/ausente = template compartilhado. */
  projectId?: string | null
}

/** Skill atribuida ao agente — referencia a colecao skills por id. */
export interface AgentSkillDto {
  /** Id da atribuicao (AgentSkill._id), usado pra remover via DELETE /skills/{id}. */
  id: string
  skillId: string
  isActive: boolean
  createdAt: string
  updatedAt?: string | null
  /** Projeto dono da atribuicao (RIC-97). Null/ausente = template compartilhado. */
  projectId?: string | null
}

/** Tool atribuida ao agente — referencia o catalogo `tools` por toolId. */
export interface AgentToolDto {
  id: string
  toolId: string
  isActive: boolean
  createdAt: string
  updatedAt?: string | null
  /** Projeto dono da atribuicao (RIC-97). Null/ausente = template compartilhado. */
  projectId?: string | null
}

/** Artefato de saida declarado do agente (RIC-73): era config.json agent_outputs. */
export interface AgentOutputDto {
  name: string
  type: string
  required: boolean
  description: string
  /** Variantes de workflow (basic/middle/sdd_simple) em que o output e produzido (RIC-101).
   *  Vazio/ausente = vale para todas. */
  workflowVariants?: string[] | null
}

/**
 * Campo estruturado que o agente emite junto da saida textual, lido pelo
 * roteamento por condicao do workflow. Distinto de AgentOutputDto, que declara
 * ARQUIVOS produzidos.
 */
export interface AgentFieldSpecDto {
  emptyAllowedWhen?: { field: string; value: string; evidenceField: string } | null
  name: string
  /** 'Text' (valor unico) ou 'List' (multiplos valores). */
  type: string
  required: boolean
  allowedValues: string[]
  description: string
}

export const AGENT_FIELD_TYPES = ['Text', 'List'] as const

export interface AgentDto {
  id: string
  name: string
  displayName: string
  description: string
  isActive: boolean
  version: string
  createdAt: string
  createdBy: string
  instructions: AgentInstructionDto[]
  skills: AgentSkillDto[]
  subAgentIds: string[]
  tools?: AgentToolDto[] | null
  /** Artefatos que o agente declara produzir (RIC-73). */
  outputs?: AgentOutputDto[] | null
  /** Escopos de conhecimento (RIC-73): era config.json knowledge.by_agent. */
  knowledgeScopes?: string[] | null
  /** Projeto dono do agente (RIC-97). Null/ausente = catalogo compartilhado. */
  projectId?: string | null
  /** Contrato de campos estruturados lidos pelas condicoes do grafo. */
  fields?: AgentFieldSpecDto[] | null
}

/**
 * Uma secao da FORMA do prompt (RIC-213). A estrutura (key/order/isSlot/template)
 * vem da forma; `content` e o dado deste agente.
 */
export interface AgentPromptSectionDto {
  key: string
  order: number
  /** true = slot preenchido pelo agente; false = texto fixo, igual para todos. */
  isSlot: boolean
  /** Texto fixo da secao (nao-slot) ou a dica de preenchimento (slot). */
  template: string
  /** Dado do agente. Vazio em slot nao preenchido e sempre vazio em secao fixa. */
  content: string
}

/**
 * Resposta de GET /api/agents/{id}/prompt-sections. `usesForm=false` distingue
 * "agente ainda nao migrado para a forma" de "agente sem conteudo": no primeiro
 * caso `sections` vem vazio e a tela nao oferece edicao por secao.
 */
export interface AgentPromptSectionsDto {
  agentId: string
  usesForm: boolean
  formId?: string | null
  formName?: string | null
  formVersion?: string | null
  sections: AgentPromptSectionDto[]
}

/** Preview do texto final montado pela forma + dados (RIC-213). */
export interface AgentRenderedPromptDto {
  agentId: string
  usesForm: boolean
  formName?: string | null
  formVersion?: string | null
  renderedPrompt: string
}

export interface UpdateAgentPromptSectionPayload {
  content: string
}

export interface ReplaceAgentOutputsPayload {
  outputs: AgentOutputDto[]
}

export interface ReplaceAgentFieldsPayload {
  fields: AgentFieldSpecDto[]
}

export interface ReplaceAgentKnowledgeScopesPayload {
  knowledgeScopes: string[]
}

export interface CreateAgentPayload {
  name: string
  description: string
  displayName?: string | null
}

export interface UpdateAgentPayload {
  name: string
  description: string
  displayName?: string | null
}

export interface AddInstructionPayload {
  category: string
  content: string
  order: number
  /** Honrado apenas para Administrador Global (RIC-97); para admin de projeto o
   * backend carimba o projeto ativo e ignora o valor enviado. */
  projectId?: string | null
}

export interface AssignSkillPayload {
  skillId: string
  /** Honrado apenas para Administrador Global (RIC-97). */
  projectId?: string | null
}

// ---- Tools (colecao tools) -------------------------------------------------
// Catalogo standalone de tools; agents.tools[].toolId referencia este catalogo.

export interface ToolDto {
  id: string
  name: string
  displayName: string
  content: string
  createdBy: string
  updatedBy?: string | null
  isActive: boolean
  createdAt: string
  updatedAt: string
  /** Projeto dono (RIC-87). Null = catalogo compartilhado. */
  projectId?: string | null
  /** Escrita permitida ao usuario da sessao (RIC-191, CatalogWritePolicy). */
  canEdit?: boolean
  /** Quando a tool e usada. Vazio = nao cadastrado. */
  whenToUse?: string
  /** Exemplo concreto de uso. Vazio = nao cadastrado. */
  example?: string
  /** Servidor MCP que serve a tool (grupo da tela). Null = nenhum servidor a anuncia. */
  serverName?: string | null
  /** Quem usa a tool, calculado pela API a partir do cadastro. So vem na listagem. */
  usedBy?: ToolUsageDto | null
}

/** Quem usa a tool: agentes (direto ou por skill), skills que a ligam ou citam e workflows. */
export interface ToolUsageDto {
  agents: ToolAgentUsageDto[]
  skills: ToolSkillUsageDto[]
  workflows: ToolWorkflowUsageDto[]
}

export interface ToolAgentUsageDto {
  id: string
  name: string
  displayName: string
  /** Atribuida direto em agents.tools. */
  direct: boolean
  /** Skills do agente que levam a tool. */
  viaSkills: string[]
}

export interface ToolSkillUsageDto {
  id: string
  name: string
  displayName: string
  /** mcp = vinculo MCP da skill aponta para a tool; mention = a skill cita a tool pelo nome. */
  link: 'mcp' | 'mention'
}

export interface ToolWorkflowUsageDto {
  id: string
  name: string
  /** Agentes do workflow que usam a tool. */
  agents: string[]
}

/** Quem invocou a tool de fato na janela recente (auditoria "mcp tool call" do gateway MCP).
 *  Meramente informativo: a auditoria guarda o usuário dono da sessão, não o agente. */
export interface ToolInvokersDto {
  toolId: string
  toolName: string
  serverName?: string | null
  windowDays: number
  totalCalls: number
  /** Passou do teto de chamadas lidas: os números são parciais. */
  truncated: boolean
  invokers: ToolInvokerDto[]
  source: string
}

export interface ToolInvokerDto {
  actorUserId: string
  actorEmail: string
  calls: number
  failures: number
  lastCallAt: string
  /** Tools do gateway chamadas ({servidor}__{tool}); numa família podem ser várias. */
  gatewayTools: string[]
}

export interface CreateToolPayload {
  name: string
  displayName?: string | null
  content?: string | null
  whenToUse?: string | null
  example?: string | null
}

export interface UpdateToolPayload {
  name: string
  displayName?: string | null
  content?: string | null
  whenToUse?: string | null
  example?: string | null
}

// ---- Skills (colecao skills) ----------------------------------------------
// Catalogo usado para resolver skillId -> nome e popular o multi-select.

export type SkillCategory =
  | 'VCS'
  | 'Knowledge'
  | 'CodeExecution'
  | 'Database'
  | 'DevOps'
  | 'Documentation'

export interface SkillParameterDto {
  name: string
  type: string
  required: boolean
  defaultValue?: string | null
  description?: string | null
}

export interface SkillDto {
  id: string
  name: string
  /** Nome de exibição (ex.: "Jira Read"). Cai no name se ausente. */
  displayName?: string | null
  description: string
  /** ESkillCategory numerico (1=VCS,2=Knowledge,3=CodeExecution,4=Database,5=DevOps,6=Documentation).
   *  O backend serializa o enum como numero (System.Text.Json default). */
  category: number
  /** Conteúdo/definição da skill em markdown (SKILL.md). */
  content?: string | null
  isActive: boolean
  createdAt: string
  createdBy: string
  /** Data da última alteração (ISO). Nasce igual a createdAt. */
  updatedAt: string
  parameters?: SkillParameterDto[]
  /** Projeto dono (RIC-87). Null = catalogo compartilhado. */
  projectId?: string | null
  /** Escrita permitida ao usuario da sessao (RIC-191, CatalogWritePolicy). */
  canEdit?: boolean
  /** RIC-201: requisitos de aplicabilidade (`namespace:valor`, ex.: `tracker:jira`).
   *  Vazio = skill universal (vale para qualquer configuracao de usuario). */
  requires?: string[]
  /** RIC-281: arquivos auxiliares da pasta da skill, projetados ao lado do SKILL.md. */
  attachments?: SkillAttachmentDto[]
}

export interface SkillAttachmentDto {
  path: string
  content: string
}

// ---- Administração do conhecimento (RAG) — /api/knowledge-admin -------------

export interface CategoryCoverageDto {
  category: string
  count: number
}

/** Cobertura por fonte (pasta de documentos indexada). */
export interface SourceCoverageDto {
  name: string
  category?: string | null
  description?: string | null
  indexedFiles: number
  eligibleFiles: number
  pct: number
}

/** Documento mais recuperado nas consultas dos ultimos 30 dias. */
export interface TopDocumentDto {
  label: string
  count: number
}

export interface KnowledgeHealthDto {
  totalDocuments: number
  totalFolderSources: number
  lastIndexedAt?: string | null
  /** KPI 1 — cobertura de indexacao. */
  indexedFiles: number
  eligibleFiles: number
  coveragePct: number
  /** KPI 2 — uso do indice em 30 dias (fontes recuperadas >= 1x). */
  retrievedDistinct: number
  usagePct: number
  /** KPI 3 — hit rate (similaridade >= 0.75) em 30 dias. Null sem consultas com score. */
  hitRatePct?: number | null
  queryCount: number
  /** KPI 4 — volume. */
  embeddingDims: number
  totalSources: number
  sourceCoverage: SourceCoverageDto[]
  topDocuments: TopDocumentDto[]
}

/** UM ARQUIVO indexado (chunks agrupados por source). */
export interface RagDocumentListItemDto {
  source: string
  category: string
  module?: string | null
  topic?: string | null
  chunks: number
  totalLength: number
  lastIndexedAt: string
}

export interface RagChunkContentDto {
  index: number
  content: string
}

export interface RagDocumentDetailDto {
  source: string
  category: string
  module?: string | null
  topic?: string | null
  lastIndexedAt: string
  chunks: RagChunkContentDto[]
}

export interface RagDocumentsPageDto {
  items: RagDocumentListItemDto[]
  total: number
  categories: CategoryCoverageDto[]
}

export interface FolderSourceDto {
  id: string
  path: string
  category: string
  description?: string | null
  recursive: boolean
  extensions: string[]
  createdAt: string
}

// ── Preflight do desktop (RIC-139) ──────────────────────────────────────────

/** Item de base runtime no preflight (Fase 0): .NET SDK, Node, WebView2. */
export interface PreflightItemDto {
  key: string
  kind: string
  present: boolean
  detail?: string | null
  installable: boolean
}

export interface BasePreflightDto {
  items: PreflightItemDto[]
  allPresent: boolean
}

/** Prontidao de um provider para o usuario (Fase 1). `functional` = veredito final. */
export interface ProviderPreflightDto {
  providerId: string
  name: string
  displayName: string
  cliTool?: string | null
  isDefault: boolean
  isRegistered: boolean
  cliInstalled: boolean
  authenticated?: boolean | null
  functional?: boolean | null
  detail?: string | null
  cliPrerequisiteKey?: string | null
}

export interface UserPreflightDto {
  providers: ProviderPreflightDto[]
  /** Id do provider LLM default do usuario (null quando ainda nao escolheu um). */
  defaultProviderId?: string | null
  /** Usuario escolheu uma LLM default (obrigatoria para liberar o sistema). */
  defaultConfigured: boolean
  /** Veredito funcional da CLI do provider DEFAULT (status ou smoke test). */
  defaultFunctional?: boolean | null
  /** Gate de subida: LLM default configurada E com a CLI funcional. */
  ready: boolean
  /** Compatibilidade: existe >= 1 provider funcional. NAO e o gate (o gate e ready). */
  hasFunctionalProvider: boolean
}

/** Veredito consolidado do gate de configuracao pos-login (RIC-157). */
export interface PreflightGateDto {
  /** Gate 1: faltam caminhos de ferramentas persistidos nesta maquina. */
  needsPathDiscovery: boolean
  /** LLM default configurada e funcional. */
  ready: boolean
  /** Administrador ou Administrador Global: isento do Gate 2. */
  exempt: boolean
  /** Gate 2: nao isento e sem LLM funcional -> travar menus exceto Config Pessoal. */
  locked: boolean
}

/** Estado da LLM padrao apos a verificacao pos-login (RIC-165). Lido do snapshot
 *  users.llmProviders — fonte unica do semaforo do header e da tela IA & Integracoes. */
export interface VerifyReadinessResult {
  hasDefault: boolean
  providerName?: string | null
  installed: boolean
  authenticated?: boolean | null
  ready: boolean
}

/** Estado de descoberta/persistencia do caminho de uma ferramenta (RIC-156/157). */
export interface ToolPathItemDto {
  tool: string
  path?: string | null
  found: boolean
}

export interface ToolPathsResultDto {
  items: ToolPathItemDto[]
  persisted: number
}

export interface InstallResultDto {
  key: string
  success: boolean
  detail?: string | null
}

/** Evento de passo de instalacao (SignalR PreflightHub). status = Running/Ok/Failed. */
export interface PreflightStepEvent {
  key: string
  label: string
  status: string
  index: number
  total: number
  detail?: string | null
}

// ── Painel Jira (RIC-255) ────────────────────────────────────────────────────
// Espelha SprintPanelDtos.cs. Tudo ja agregado no backend: a tela nao recalcula.

export type SprintPanelBucket = 'todo' | 'development' | 'codeReview' | 'testing' | 'done' | 'unmapped'
export type SprintPanelHealth = 'onTrack' | 'attention' | 'late'

export interface SprintPanelTally {
  issueCount: number
  estimatedDays: number
}

export interface SprintPanelPeriod {
  sprintName: string | null
  startDate: string | null
  endDate: string | null
  businessDaysTotal: number
  businessDaysElapsed: number
}

export interface SprintPanelBucketDto {
  bucket: SprintPanelBucket
  label: string
  tally: SprintPanelTally
  statuses: string[]
}

export interface SprintPanelPace {
  metric: 'issues' | 'points'
  completedPercent: number
  elapsedPercent: number
  deltaPercentagePoints: number
  health: SprintPanelHealth
  completedPercentByDays: number
}

export interface SprintPanelCoverage {
  issuesTotal: number
  issuesWithoutEstimate: number
  estimatedPercent: number
  subTasksExcluded: number
}

export interface SprintPanelRework {
  key: string
  summary: string
  status: string
  bucket: SprintPanelBucket | 'excluded'
  assigneeName: string | null
  estimatedDays: number
  originKey: string | null
  originLinkType: string | null
  qaName?: string | null
  reportedAt?: string | null
  url?: string | null
  originUrl?: string | null
}

export interface SprintPanelIssueHistory {
  previousAssignee: string | null
  daysInStatus: number | null
}

export interface SprintPanelIssue {
  key: string
  url: string | null
  summary: string
  status: string
  bucket: SprintPanelBucket | 'excluded'
  assigneeName: string | null
  estimatedDays: number
  addedAfterSprintStart: boolean | null
  developmentEvidence?: { sourceKey: string; completedAt: string; reason: string } | null
  /** Campo "Desenvolvedor" da issue no Jira; null quando vazio. */
  developerName?: string | null
}

export interface SprintPanel {
  period: SprintPanelPeriod
  committed: SprintPanelTally
  buckets: SprintPanelBucketDto[]
  inProgress: SprintPanelTally
  pace: SprintPanelPace
  coverage: SprintPanelCoverage
  rework: SprintPanelRework[]
  reworkTally: SprintPanelTally
  issues: SprintPanelIssue[]
  unmappedStatuses: string[]
  fetchedAt: string
}

export interface SprintPanelSprintOption {
  id: number | null
  name: string
  state: string | null
  startDate: string | null
  endDate: string | null
}

/** Tela "Handoff e Tokens" (GET /api/handoffs): a passagem de bastao entre etapas de uma
 *  execucao, com o que custou produzir a entrega. Espelha HandoffDto do backend. */
export type HandoffKind = 'forward' | 'return' | 'final'
export type HandoffStatus = 'delivered' | 'waiting' | 'closed' | 'failed' | 'interrupted'

export interface HandoffDto {
  id: string
  executionId: string
  issueKey?: string | null
  issueTitle?: string | null
  workflowName?: string | null
  executionStatus: string
  fromAgent: string
  fromStepOrder: number
  /** Agentes que atuaram na etapa de origem; mais de um em mesa redonda. */
  agents: string[]
  toAgent?: string | null
  toStepOrder?: number | null
  kind: HandoffKind
  status: HandoffStatus
  requiresApproval: boolean
  startedAt: string
  handedOffAt: string
  receivedAt?: string | null
  waitSeconds?: number | null
  durationSeconds?: number | null
  tokens: number
  costUsd: number
  costReported?: boolean | null
  turns?: number | null
  runs: number
  retries: number
  outputSummary?: string | null
  /** Arquivo da entrega: o handoff vai por referencia ao prompt do passo seguinte. */
  artifactPath?: string | null
  executionMode?: string | null
}

export interface HandoffsDto {
  days: number
  executions: number
  items: HandoffDto[]
}

// ── Scripts de banco (db_scripts) ──────────────────────────────────────────
// Script editavel no Portal e executado em DEV ou PROD pelas tools db_script_*.
// Pipeline, filtro e update sao o TEXTO JSON com placeholders {"$param":"Nome"}.

export type DbScriptParameterType = 'guid' | 'guid[]' | 'string' | 'string[]' | 'int' | 'int[]' | 'bool' | 'date'
export type DbScriptStepKind = 'aggregate' | 'datadogRumViews' | 'deleteMany' | 'updateMany' | 'updateOne'
export type DbScriptRunMode = 'extract' | 'dryRun' | 'apply'
export type DbScriptRunStatus = 'queued' | 'running' | 'succeeded' | 'failed' | 'cancelled'

export interface DbScriptParameter {
  name: string
  type: DbScriptParameterType
  required: boolean
  label: string | null
  description: string | null
}

export interface DbScriptStep {
  id: string
  kind: DbScriptStepKind
  collection: string
  pipeline: string | null
  filter: string | null
  update: string | null
  columns: string[] | null
}

export interface DbScriptDto {
  id: string
  projectId: string | null
  key: string
  name: string
  description: string
  category: string
  version: number
  isActive: boolean
  capabilities: string[]
  environments: string[]
  parameters: DbScriptParameter[]
  steps: DbScriptStep[]
  legacySource: string | null
  createdBy: string
  createdAt: string
  updatedBy: string | null
  updatedAt: string
  writes: boolean
}

export interface DbScriptInput {
  key: string
  name: string
  description: string | null
  category: string | null
  isActive: boolean
  capabilities: string[]
  environments: string[]
  parameters: DbScriptParameter[]
  steps: DbScriptStep[]
}

export interface DbScriptVersionDto {
  id: string
  scriptId: string
  version: number
  snapshot: DbScriptDto
  changedBy: string
  changedAt: string
}

export interface DbScriptRunDto {
  id: string
  projectId: string
  scriptId: string
  scriptKey: string
  scriptVersion: number
  environment: string
  tenant: string
  tenantDatabase: string
  parameters: Record<string, string>
  mode: DbScriptRunMode
  dryRunId: string | null
  issue: string | null
  outputDirectory: string
  status: DbScriptRunStatus
  progress: { percent: number; processed: number; total: number; stepId: string | null }
  files: Array<{ stepId: string; path: string; rows: number; role: string }>
  writeResults: Array<{ stepId: string; kind: string; matched: number; modified: number; deleted: number; simulated: boolean }>
  requestedBy: string
  origin: string
  host: string
  createdAt: string
  startedAt: string | null
  finishedAt: string | null
  error: string | null
  readWindow?: { from: string; to: string } | null
}

export interface DbScriptRunPayload {
  script: string
  environment: string
  tenant: string
  parameters: Record<string, string>
  mode?: DbScriptRunMode
  dryRunId?: string | null
  issue?: string | null
  outputPath?: string | null
}

export interface DbScriptTenantDto {
  client: string
  smallName: string | null
  database: string
}
