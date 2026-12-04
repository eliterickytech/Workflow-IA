import { PoDialog } from '../../components/po/Dialog'
import { PoButton } from '../../components/po/Controls'
import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useExecuteActivity, useSubProjects, useUpdateActivitySubProjects } from '../../hooks/useActivities'
import { useWorkflow } from '../../hooks/useWorkflows'
import { isProviderUsable, useLlmProviders, useLlmProviderReadiness } from '../../hooks/useLlmProviders'
import { useMySettings } from '../../hooks/useUserSettings'
import { CliTerminal } from '../../components/cli/CliTerminal'
import type { ActivityDto } from '../../types/api'
import { isActivityFinished } from '../../lib/activityExecution'

type Mode = 'choose' | 'login-terminal'

interface Props {
  activity: ActivityDto
  onClose: () => void
}

export function LaunchCliModal({ activity, onClose }: Props) {
  const navigate = useNavigate()
  const { data: providers } = useLlmProviders()
  const { data: readinessList, refetch: refetchReadiness } = useLlmProviderReadiness()
  const { data: mySettings, isLoading: settingsLoading } = useMySettings()
  const [providerId, setProviderId] = useState<string>('')
  const [loginProviderId, setLoginProviderId] = useState<string>('')
  const [routeMode, setRouteMode] = useState<'' | 'api' | 'cli'>('')
  const launchId = useRef(crypto.randomUUID())
  const [mode, setMode] = useState<Mode>('choose')
  const execute = useExecuteActivity()
  const { data: workflow, isLoading: workflowLoading, isError: workflowError } = useWorkflow(activity.workflowId ?? null)
  const { data: subProjects, isLoading: targetsLoading } = useSubProjects(activity.projectId)
  const updateTargets = useUpdateActivitySubProjects()
  const [targetIds, setTargetIds] = useState<string[]>(activity.subProjectIds ?? [])
  const firstAgent = [...(workflow?.steps ?? [])].sort((a, b) => a.order - b.order)[0]?.agentName
  const requiresTarget = !!firstAgent && ['ExpertDeveloper', 'FrontendSpecialist', 'CodeReviewer'].includes(firstAgent)
  const missingTarget = requiresTarget && targetIds.length === 0

  /**
   * Pre-selecao: a LLM padrao da Configuracao pessoal (defaultLlmProviderId),
   * quando esta no catalogo e e usavel; senao, o primeiro provider usavel.
   * Espera as configuracoes carregarem para o padrao nao perder a corrida.
   */
  useEffect(() => {
    if (providerId || settingsLoading || !providers || providers.length === 0) return
    const usable = (id: string) => isProviderUsable(readinessList?.find((r) => r.providerId === id))
    const defaultId = mySettings?.defaultLlmProviderId
    const preferred = defaultId ? providers.find((p) => p.id === defaultId && usable(p.id)) : undefined
    const pick = preferred ?? providers.find((p) => usable(p.id))
    if (pick) setProviderId(pick.id)
  }, [providers, readinessList, providerId, mySettings, settingsLoading])

  const readinessOf = (id: string) => readinessList?.find((r) => r.providerId === id)

  useEffect(() => { setRouteMode('') }, [providerId])

  const selectedReadiness = readinessOf(providerId)
  const [executionChannel, setExecutionChannel] = useState('Local')
  useEffect(() => { setExecutionChannel('Local') }, [providerId])
  const selectedCliReady = !!selectedReadiness
    && selectedReadiness.cliInstalled && selectedReadiness.cliAuthenticated !== false
  const preferredRoute = mySettings?.llmProviders?.find((p) => p.llmProviderId === providerId)?.preferredChannel
  const effectiveRouteMode = routeMode || preferredRoute || (selectedCliReady ? 'cli' : selectedReadiness?.apiKeyReady ? 'api' : '')
  const routeReady = effectiveRouteMode === 'api' ? !!selectedReadiness?.apiKeyReady : selectedCliReady

  /**
   * Providers que a gente consegue conectar daqui: a CLI existe no host, mas
   * nao ha sessao autenticada. Sem CLI instalada nao ha o que logar — o texto
   * do card ja orienta a instalar.
   */
  const connectable = (providers ?? []).filter((p) => {
    const ready = readinessOf(p.id)
    return !isProviderUsable(ready) && !!ready?.cliInstalled
  })

  const startLogin = (id: string) => {
    setLoginProviderId(id)
    setMode('login-terminal')
  }

  const finishLogin = () => {
    void refetchReadiness()
    setMode('choose')
  }

  /**
   * Modo orquestrado pelo servidor: POST /api/activities/{id}/execute.
   * Desde a RIC-119 o disparo apenas ENFILEIRA a execução e retorna na hora —
   * não aguarda etapa nenhuma. Um worker separado a reivindica e conduz cada
   * etapa pelo backend MAF unificado; a tela ao vivo acompanha pelo change
   * stream. Por isso navegamos para /live sem ler resultado final da resposta:
   * ela vem como "na fila" (isQueued) até o worker pegar. Pausa em
   * AwaitingApproval — o operador aprova pelo painel amarelo na tela ao vivo.
   */
  const handleExecuteServer = async () => {
    if (!routeReady || isActivityFinished(activity.lastExecutionStatus) || missingTarget || workflowLoading || workflowError) return
    try {
      const previous = [...(activity.subProjectIds ?? [])].sort().join(',')
      if ([...targetIds].sort().join(',') !== previous)
        await updateTargets.mutateAsync({ id: activity.id, subProjectIds: targetIds })
      await execute.mutateAsync({
        id: activity.id,
        llmProviderId: providerId,
        executionRouteMode: effectiveRouteMode || undefined,
        executionChannel,
        requestId: launchId.current,
      })
      onClose()
      navigate(`/activities/${activity.id}/live`)
    } catch {
      /* erro tratado pelo interceptor */
    }
  }

  return (
    <div className="modal-scrim">
      <PoDialog className={`modal ${mode === 'login-terminal' ? 'w-860' : 'w-620'}`}>
        <div className="modal-head">
          <div>
            <i className="fa-solid fa-play u-mr-8 u-t-primary"></i>
            <b>Executar atividade</b>
            <small className="muted u-ml-8">{activity.code}</small>
          </div>
          <PoButton className="modal-x" onClick={onClose}><i className="fa-solid fa-xmark"></i></PoButton>
        </div>

        <div className="modal-body u-col u-gap-14">
          <div className="muted u-fs-13">
            <b className="u-t-fg1">{activity.title}</b>
            <div className="u-mt-4 u-fs-12">
              Projeto: <b>{activity.projectName ?? ''}</b><br/>
              {activity.workflowName && <> Workflow: <b>{activity.workflowName}</b></>}
            </div>
          </div>

          {mode === 'login-terminal' && (
            <>
              <div className="modal-warn u-fs-11">
                <i className="fa-solid fa-circle-info"></i>&nbsp;
                A CLI vai imprimir um <b>codigo de pareamento</b> e uma <b>URL</b> abaixo. Abra a URL
                no browser, informe o codigo e conclua o login. A credencial fica guardada pela
                propria CLI na sua maquina — o orquestrador nao recebe usuario, senha nem token.
              </div>
              <CliTerminal mode="login" llmProviderId={loginProviderId} onExit={finishLogin} onAuthenticated={finishLogin} />
            </>
          )}

          {mode === 'choose' && (
            <>
              <div className="fld">
                <label>Subprojetos de destino{requiresTarget ? ' (obrigatório)' : ''}</label>
                <div className="u-row u-gap-6" style={{ flexWrap: 'wrap' }}>
                  {(subProjects ?? []).filter(s => s.isActive).map(s => (
                    <PoButton key={s.id} className={`chip${targetIds.includes(s.id) ? ' chip-on' : ''}`} aria-pressed={targetIds.includes(s.id)}
                      onClick={() => setTargetIds(ids => ids.includes(s.id) ? ids.filter(id => id !== s.id) : [...ids, s.id])}>
                      {s.name}
                    </PoButton>
                  ))}
                </div>
                {missingTarget && <small className="muted">Selecione o destino do desenvolvimento. O padrão do agente não escolhe o repositório.</small>}
                {workflowError && <small className="u-t-danger">Não foi possível conferir o workflow. Reabra esta janela para tentar novamente.</small>}
              </div>
              <div>
                <label className="form-label">Escolha o provider</label>
                <div className="cli-grid">
                  {(providers ?? []).map((opt) => {
                    const selected = providerId === opt.id
                    const ready = readinessOf(opt.id)
                    const usable = isProviderUsable(ready)
                    return (
                      <PoButton
                        key={opt.id}
                        type="button"
                        onClick={() => usable && setProviderId(opt.id)}
                        disabled={!usable}
                        title={!usable ? (ready?.cliDetail ?? 'Provider nao configurado.') : undefined}
                        className={`cli-pick${selected ? ' on' : ''}`}
                      >
                        <div className="u-row u-items-center u-gap-8">
                          <i className={opt.icon ?? 'fa-solid fa-microchip'}></i>
                          <b>{opt.displayName}</b>
                          {selected && <i className="fa-solid fa-check cli-pick-check"></i>}
                          {ready?.apiKeyReady && <i className="fa-solid fa-key u-fs-11" title="Token de API cadastrado"></i>}
                        </div>
                        {usable
                          ? <code>{opt.name}</code>
                          : <small className="u-t-failed u-fs-11">
                              {ready?.cliInstalled ? 'Nao autenticado' : 'CLI nao instalada'} — configure em IA&amp;MCP
                            </small>}
                      </PoButton>
                    )
                  })}
                  {(!providers || providers.length === 0) && (
                    <div className="muted u-fs-12">Nenhum provider cadastrado. Cadastre em Configuracao.</div>
                  )}
                </div>
              </div>

              {connectable.length > 0 && (
                <div>
                  <label className="form-label">Conectar um provider</label>
                  <div className="u-row u-gap-8 u-wrap">
                    {connectable.map((p) => (
                      <PoButton
                        key={p.id}
                        type="button"
                        className="btn-mini ghost"
                        onClick={() => startLogin(p.id)}
                      >
                        <i className="fa-solid fa-right-to-bracket"></i>&nbsp;Conectar {p.displayName}
                      </PoButton>
                    ))}
                  </div>
                  <small className="muted block u-fs-11 u-mt-4">
                    Roda o login da CLI aqui no Portal e mostra o device-flow. Voce conclui no
                    browser; nenhuma senha passa pelo orquestrador.
                  </small>
                </div>
              )}

              {selectedReadiness && (
                <div>
                  <label className="form-label">Como executar este provider</label>
                  <div className="u-row u-gap-8">
                    <PoButton
                      type="button"
                      className={`btn-mini ghost${effectiveRouteMode === 'api' ? ' on' : ''}`}
                      aria-pressed={effectiveRouteMode === 'api'}
                      disabled={!selectedReadiness.apiKeyReady}
                      onClick={() => setRouteMode('api')}
                    >
                      <i className="fa-solid fa-key"></i>&nbsp;API Key (servidor)
                    </PoButton>
                    <PoButton
                      type="button"
                      className={`btn-mini ghost${effectiveRouteMode === 'cli' ? ' on' : ''}`}
                      aria-pressed={effectiveRouteMode === 'cli'}
                      disabled={!selectedCliReady}
                      onClick={() => setRouteMode('cli')}
                    >
                      <i className="fa-solid fa-terminal"></i>&nbsp;Sessao CLI
                    </PoButton>
                  </div>
                  <small className="muted block u-fs-11 u-mt-4">
                    API key usa o token cadastrado e tem cobranca por uso. Sessao CLI usa a autenticacao da ferramenta instalada.
                  </small>
                </div>
              )}

              {selectedReadiness?.executionChannels && <div className="fld">
                <label>Canal de execucao</label>
                <div className="u-row u-gap-8 u-wrap">
                  {selectedReadiness.executionChannels.filter(channel => channel.channel !== 'Api').map(channel => <PoButton
                    key={channel.channel} type="button" disabled={!channel.ready}
                    aria-pressed={executionChannel === channel.channel} title={channel.detail}
                    onClick={() => setExecutionChannel(channel.channel)}>
                    {channel.channel === 'Local' ? 'Local' : 'Remoto'} · {channel.ready ? 'Disponivel' : 'Pendente de configuracao'}
                  </PoButton>)}
                </div>
                {selectedReadiness.executionChannels.map(channel => <div key={channel.channel} className="u-col u-gap-4">
                  <small className="muted">{channel.channel}: {channel.detail}</small>
                  <small>Configuracao: {channel.configured ? 'cadastrada' : 'pendente'} · Autenticacao: {channel.authentication === 'VerifiedLogin' ? 'login verificado' : channel.authentication === 'AutomationKeyUnverified' ? 'chave cadastrada, nao verificada' : 'nao verificada'} · Executor: {channel.executor ?? 'nao definido'}</small>
                  <small>Capacidades: {channel.capabilities.length ? channel.capabilities.join(', ') : 'nao comprovadas'}</small>
                </div>)}
              </div>}

              <div className="modal-warn u-fs-11">
                <i className="fa-solid fa-circle-info"></i>&nbsp;
                O Portal executa as etapas do workflow pelo metodo escolhido e pausa nas aprovacoes para voce decidir.
              </div>
            </>
          )}

        </div>

        <div className="modal-foot">
          <PoButton type="button" className="btn-mini ghost" onClick={onClose}>
            Fechar
          </PoButton>
          {mode === 'choose' && (
            <PoButton
              type="button"
              className="btn-mini brand"
              onClick={handleExecuteServer}
              disabled={execute.isPending || updateTargets.isPending || !providerId || !routeReady || missingTarget || workflowLoading || workflowError || targetsLoading || isActivityFinished(activity.lastExecutionStatus)}
              title="POST /api/activities/{id}/execute - WorkflowRuntime dispara cada step pelo provider escolhido (por Id)"
            >
              {execute.isPending
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i>&nbsp;Disparando…</>
                : <><i className="fa-solid fa-server"></i>&nbsp;Executar no servidor</>}
            </PoButton>
          )}
          {mode === 'login-terminal' && (
            <PoButton type="button" className="btn-mini brand" onClick={finishLogin}>
              <i className="fa-solid fa-rotate"></i> Concluí o login — verificar
            </PoButton>
          )}
        </div>
      </PoDialog>
    </div>
  )
}
