import { PoButton } from '../po/Controls'
import { useEffect, useRef, useState } from 'react'
import * as signalR from '@microsoft/signalr'
import { Terminal } from '@xterm/xterm'
import { FitAddon } from '@xterm/addon-fit'
import '@xterm/xterm/css/xterm.css'
import { getToken } from '../../lib/token'
import { stopAfterStart } from '../../lib/signalr'

interface Props {
  /** Obrigatorio no modo `workflow`; ignorado no modo `login`. */
  activityId?: string
  llmProviderId: string
  /**
   * `workflow` (padrao) roda a atividade na CLI. `login` roda o comando de
   * autenticacao do provider e espelha o device-flow (codigo + URL) aqui — o
   * usuario conclui o OAuth no browser. `test` roda um smoke headless (prompt
   * trivial) que responde e encerra: mostra o ida-e-volta e o exit code prova
   * se a CLI esta autenticada/funcional.
   */
  mode?: 'workflow' | 'login' | 'test'
  /** Prompt enviado no modo `test`, exibido no terminal antes da resposta. */
  testPrompt?: string
  onSessionStarted?: (sessionId: string) => void
  onExit?: (exitCode: number) => void
  /**
   * Modo `login`: disparado quando o BACKEND detecta o callback de sucesso da CLI
   * na saida do PTY (evento SignalR `LoginSucceeded`). Nesse momento o snapshot
   * `authenticated=true` JA esta gravado no banco — o pai so precisa refazer o
   * fetch do status (tela + bolinha do header ficam verdes sem esperar o exit).
   */
  onAuthenticated?: () => void
}

/**
 * Terminal mirror conectado ao Hub SignalR /hubs/cli.
 * - Inicia sessao via invoke("Start", activityId, llmProviderId) -> sessionId
 *   (o backend resolve a CLI a partir do Id do provider — contrato by-Id)
 * - Recebe "Output" do server e escreve no xterm.js
 * - Captura input do usuario no terminal e envia via invoke("SendInput", sid, text)
 *
 * Limitacao MVP: o backend usa Process+Redirect (nao PTY real). CLIs interativas
 * geralmente vao para modo nao-interativo. O canal funciona pra leitura.
 */
export function CliTerminal({ activityId, llmProviderId, mode = 'workflow', testPrompt, onSessionStarted, onExit, onAuthenticated }: Props) {
  const containerRef = useRef<HTMLDivElement | null>(null)
  const termRef = useRef<Terminal | null>(null)
  const fitRef = useRef<FitAddon | null>(null)
  const connRef = useRef<signalR.HubConnection | null>(null)
  const sessionIdRef = useRef<string | null>(null)
  const [status, setStatus] = useState<'connecting' | 'running' | 'exited' | 'error'>('connecting')
  const [error, setError] = useState<string | null>(null)

  // Callbacks em ref: o efeito de sessao NAO pode depender deles. Se dependesse,
  // qualquer re-render do pai (ex.: refetch apos onExit) recriaria onExit/onSessionStarted
  // e re-executaria o efeito, RE-SPAWNANDO a CLI — o loop eterno de "autenticar de novo".
  const onExitRef = useRef(onExit)
  const onSessionStartedRef = useRef(onSessionStarted)
  const onAuthenticatedRef = useRef(onAuthenticated)
  useEffect(() => {
    onExitRef.current = onExit
    onSessionStartedRef.current = onSessionStarted
    onAuthenticatedRef.current = onAuthenticated
  })

  useEffect(() => {
    const container = containerRef.current
    if (!container) return

    const term = new Terminal({
      fontFamily: 'Consolas, "Cascadia Mono", monospace',
      fontSize: 12,
      theme: { background: '#1a1a1a', foreground: '#d4d4d4' },
      cursorBlink: true,
      convertEol: true,
    })
    const fit = new FitAddon()
    term.loadAddon(fit)
    term.open(container)
    termRef.current = term
    fitRef.current = fit

    // O fit so roda com o container ja medido e com o terminal vivo. Num
    // container 0x0 (modal ainda abrindo) o FitAddon manda um resize invalido e
    // o refresh que o xterm agenda estoura depois do dispose com
    // "Cannot read properties of undefined (reading 'dimensions')" — o que o
    // StrictMode e o HMR reproduzem a cada remontagem. O ResizeObserver ja
    // dispara na primeira medicao, entao substitui o fit sincrono.
    let disposed = false
    const safeFit = () => {
      if (disposed || container.clientWidth === 0 || container.clientHeight === 0) return
      try { fit.fit() } catch {/* layout em transicao */}
    }
    const resizeObserver = new ResizeObserver(safeFit)
    resizeObserver.observe(container)

    const token = getToken() ?? ''

    const conn = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/cli', { accessTokenFactory: () => token })
      .withAutomaticReconnect()
      .build()

    conn.on('Output', (sid: string, chunk: string) => {
      if (sid !== sessionIdRef.current) return
      term.write(chunk)
    })
    conn.on('Exit', (sid: string, code: number) => {
      if (sid !== sessionIdRef.current) return
      term.writeln(`\r\n\x1b[33m[sessao encerrada com exit code ${code}]\x1b[0m`)
      setStatus('exited')
      onExitRef.current?.(code)
    })
    // Backend detectou o callback de sucesso do login na saida do PTY e JA gravou
    // authenticated=true no banco — basta o pai refazer o fetch do status.
    conn.on('LoginSucceeded', (sid: string) => {
      if (sid !== sessionIdRef.current) return
      term.writeln(`\r\n\x1b[32m[autenticacao confirmada — credencial registrada no orquestrador]\x1b[0m`)
      onAuthenticatedRef.current?.()
    })

    // Encaminha digitacao do terminal pro stdin do processo.
    term.onData((data) => {
      const sid = sessionIdRef.current
      if (!sid) return
      conn.invoke('SendInput', sid, data).catch(() => {/* ignore */})
    })

    connRef.current = conn
    let cancelled = false
    const started = conn.start()

    ;(async () => {
      try {
        await started
        if (cancelled) return
        term.writeln(
          mode === 'login'
            ? `\x1b[36m[conectado ao orquestrador, abrindo o login da CLI...]\x1b[0m`
            : mode === 'test'
              ? `\x1b[36m[conectado ao orquestrador, testando a conexao com a LLM...]\x1b[0m`
              : `\x1b[36m[conectado ao orquestrador, iniciando o provider selecionado...]\x1b[0m`,
        )
        if (mode === 'test' && testPrompt) {
          term.writeln(`\x1b[90m> ${testPrompt}\x1b[0m`)
        }
        const sessionId = mode === 'login'
          ? await conn.invoke<string>('StartLogin', llmProviderId)
          : mode === 'test'
            ? await conn.invoke<string>('StartSmokeTest', llmProviderId)
            : await conn.invoke<string>('Start', activityId, llmProviderId)
        if (cancelled) return
        sessionIdRef.current = sessionId
        setStatus('running')
        onSessionStartedRef.current?.(sessionId)
      } catch (e: unknown) {
        // Suprime erros "Connection stopped during negotiation" causados por
        // React StrictMode (mount->cleanup->mount em dev). Tambem suprime
        // qualquer erro pos-unmount.
        if (cancelled) return
        const msg = e instanceof Error ? e.message : String(e)
        if (/stopped during negotiation/i.test(msg)) return
        setError(msg)
        setStatus('error')
        term.writeln(`\r\n\x1b[31m[falha ao iniciar sessao: ${msg}]\x1b[0m`)
      }
    })()

    // Desmontar apenas DESANEXA do stream. Encerrar aqui matava a CLI no meio
    // da execucao so porque o usuario fechou o modal ou trocou de tela (RIC-118)
    // — encerrar e acao explicita, via stopSession().
    return () => {
      cancelled = true
      disposed = true
      resizeObserver.disconnect()
      stopAfterStart(conn, started)
      term.dispose()
    }
    // onExit/onSessionStarted lidos via ref de proposito — inclui-los re-spawnaria a CLI.
  }, [activityId, llmProviderId, mode, testPrompt])

  /**
   * Encerra a sessao de verdade (mata o processo da CLI). Unico caminho que
   * para a execucao — fechar o modal ou trocar de tela nao para mais.
   */
  const stopSession = () => {
    const sid = sessionIdRef.current
    const conn = connRef.current
    if (!sid || !conn || conn.state !== signalR.HubConnectionState.Connected) return
    conn.invoke('Stop', sid).catch(() => {/* ignore */})
  }

  return (
    <div className="u-col u-gap-6">
      <div className="u-row u-justify-between u-items-center u-fs-11">
        <span className="muted-2">
          {status === 'connecting' && <><i className="fa-solid fa-circle-notch fa-spin"></i> conectando…</>}
          {status === 'running' && <><i className="fa-solid fa-circle u-t-run"></i> rodando</>}
          {status === 'exited' && <><i className="fa-solid fa-circle muted-2"></i> encerrada</>}
          {status === 'error' && <><i className="fa-solid fa-circle-exclamation u-t-failed"></i> erro</>}
        </span>
        <span className="u-row u-items-center u-gap-8">
          {error && <span className="u-t-failed">{error}</span>}
          {status === 'running' && (
            <PoButton type="button" className="btn-mini ghost" onClick={stopSession}>
              <i className="fa-solid fa-stop"></i>&nbsp;Encerrar sessao
            </PoButton>
          )}
        </span>
      </div>
      {status === 'running' && mode === 'workflow' && (
        <small className="muted-2 u-fs-11">
          Pode fechar esta tela: a sessao continua rodando e voce reata quando voltar.
        </small>
      )}
      <div ref={containerRef} className="cli-term" />
    </div>
  )
}
