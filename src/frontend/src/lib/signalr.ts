import { HubConnectionBuilder, HubConnection, LogLevel } from '@microsoft/signalr'
import { getToken } from './token'

const baseURL = import.meta.env.VITE_API_BASE_URL ?? ''

/**
 * Cria a conexao SignalR com o OrchestratorHub. O JWT vai via accessTokenFactory
 * (o backend le `access_token` da query string para WebSocket).
 */
function createHubConnection(hubPath: string): HubConnection {
  return new HubConnectionBuilder()
    .withUrl(`${baseURL}${hubPath}`, {
      accessTokenFactory: () => getToken() ?? '',
    })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.Warning)
    .build()
}

/**
 * Encerra a conexao SOMENTE depois que o start terminar (com sucesso ou falha).
 * Chamar `stop()` no meio do handshake e o que produz
 * "Failed to start the connection: The connection was stopped during negotiation"
 * no console — o StrictMode do React e o HMR do vite montam, desmontam e remontam
 * o efeito antes de a negociacao fechar, e o `catch` do chamador nao cala o log
 * porque quem escreve e o logger interno do SignalR.
 */
export function stopAfterStart(connection: HubConnection, started: Promise<unknown>): void {
  void started
    .catch(() => {/* falha de start ja e tratada por quem chamou */})
    .then(() => connection.stop())
    .catch(() => {/* conexao ja encerrada */})
}

/**
 * Inicia a conexao e devolve o encerrador pronto para o cleanup do efeito. O
 * encerrador respeita o ciclo do `stopAfterStart` e os callbacks nao disparam
 * depois do descarte.
 */
export function startHubConnection(
  connection: HubConnection,
  handlers?: { onStarted?: () => void; onFailed?: (error: unknown) => void },
): () => void {
  let disposed = false

  const started = connection.start().then(
    () => { if (!disposed) handlers?.onStarted?.() },
    (error: unknown) => { if (!disposed) handlers?.onFailed?.(error) },
  )

  return () => {
    disposed = true
    stopAfterStart(connection, started)
  }
}

/**
 * Eventos que o OrchestratorHub envia a TODOS os clientes conectados. Cada tela abre a propria
 * conexao e escuta so o que lhe interessa (gates, notificacoes, painel); sem handler, o cliente
 * SignalR registra um aviso a cada evento recebido. Com uma sessao do harness ligada, cada hook
 * atualiza a execucao e dispara um ExecutionChanged: o console virava uma enxurrada de
 * "No client method with the name 'executionchanged' found". O handler vazio diz que o evento
 * e conhecido e, nesta conexao, ignorado de proposito.
 */
const ORCHESTRATOR_HUB_EVENTS = [
  'ExecutionStarted',
  'ExecutionChanged',
  'GatePending',
  'GateDecided',
  'NotificationReceived',
  'DbScriptRunChanged',
] as const

const ignoreEvent = () => {}

export function createOrchestratorConnection(): HubConnection {
  const connection = createHubConnection('/hubs/orchestrator')
  for (const event of ORCHESTRATOR_HUB_EVENTS) connection.on(event, ignoreEvent)
  return connection
}

/**
 * Conexao com o PreflightHub (RIC-139): o cliente invoca `Install(keys)` e recebe
 * eventos `PreflightStep` (Running -> Ok/Failed) por item.
 */
export function createPreflightConnection(): HubConnection {
  return new HubConnectionBuilder()
    .withUrl(`${baseURL}/hubs/preflight`, {
      accessTokenFactory: () => getToken() ?? '',
    })
    .configureLogging(LogLevel.Warning)
    .build()
}

/**
 * Conexao com o EnvironmentSyncHub (RIC-197): o cliente invoca `Run(key?)` e recebe
 * eventos `SyncProgress` (processo, status, item corrente, N de M) durante o sync.
 * Sem reconexao automatica — a chamada e pontual, no padrao do preflight.
 */
export function createEnvironmentSyncConnection(): HubConnection {
  return new HubConnectionBuilder()
    .withUrl(`${baseURL}/hubs/environment-sync`, {
      accessTokenFactory: () => getToken() ?? '',
    })
    .configureLogging(LogLevel.Warning)
    .build()
}
