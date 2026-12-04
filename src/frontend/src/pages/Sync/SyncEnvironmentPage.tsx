import { PoBreadcrumb, PoButton, PoSelect } from '../../components/po/Controls'
import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { useQueryClient } from '@tanstack/react-query'
import { KpiCard, StatCard } from '../../components/widgets/Widgets'
import { useConfirm } from '../../components/feedback/Feedback'
import { useAuth } from '../../lib/auth'
import { useProjects } from '../../hooks/useProjects'
import { isSettled } from '../../lib/syncStatus'
import { environmentSyncKey, runEnvironmentSync, useSyncState } from '../../hooks/useEnvironmentSync'
import {
  useCatalogSyncStatus,
  usePruneCatalogSync,
  useRunCatalogSync,
  type CatalogSyncRunResult,
} from '../../hooks/useCatalogSync'
import type { SyncProcessDto, SyncProgressEvent } from '../../types/api'
import { type LiveProgress } from './EnvironmentSyncSection'
import { CatalogSyncSection } from './CatalogSyncSection'
import { describeCatalogError, fmtDateTime } from './syncLabels'

import { SyncGroups } from './SyncGroups'
import { syncGroups } from './synchronizationGroups'

const fmtDate = (iso: string) => new Date(iso).toLocaleDateString('pt-BR')
const fmtTime = (iso: string) => new Date(iso).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })

/** Pagina unica por grupos: consulta sem sincronizar, accordions fechados por projeto.
 * Links antigos com ?tab= continuam abrindo a mesma pagina. */
export function SyncEnvironmentPage() {
  const navigate = useNavigate()
  const [params, setParams] = useSearchParams()
  const queryClient = useQueryClient()
  const confirm = useConfirm()
  const { isAdmin, isGlobalAdmin, user, refreshUser } = useAuth()
  const { data: projects } = useProjects(isGlobalAdmin)
  const projectId = isGlobalAdmin ? params.get('projectId') ?? user?.projectId ?? projects?.find(p => p.isActive)?.id : undefined
  const projectReady = !isGlobalAdmin || !!projectId
  const currentProject = useRef(projectId)
  currentProject.current = projectId

  const returnTo = params.get('returnTo')
  // ── Ambiente (banco -> disco) ─────────────────────────────────────────────
  const [operationRunning, setOperationRunning] = useState(false)
  const state = useSyncState(projectReady && !operationRunning, projectId, true)
  const [activeGroup, setActiveGroup] = useState<string | null>(null)
  const [live, setLive] = useState<Record<string, LiveProgress>>({})
  const [running, setRunning] = useState(false)
  const [runError, setRunError] = useState<string | null>(null)

  const onStep = useCallback((ev: SyncProgressEvent) => {
    setLive((prev) => {
      const previous = prev[ev.processKey]
      const reported = ev.status === 'Running' && ev.itemTotal > 0
      const itemTotal = reported ? ev.itemTotal : previous?.itemTotal || ev.itemTotal
      const itemIndex = ev.status === 'Completed' ? itemTotal
        : reported ? ev.itemIndex : previous?.itemIndex ?? 0
      return {
        ...prev,
        [ev.processKey]: { status: ev.status, itemIndex, itemTotal, currentItem: ev.currentItem, error: ev.error },
      }
    })
  }, [])

  const runEnvironment = useCallback(
    async (key?: string) => {
      setRunning(true)
      setRunError(null)
      setActiveGroup(key ?? null)
      setLive({})
      try {
        const selected = projectId
        const queryKey = [...environmentSyncKey, selected ?? 'active', 'unified']
        await queryClient.cancelQueries({ queryKey })
        const result = await runEnvironmentSync(ev => { if (currentProject.current === selected) onStep(ev) }, key, selected)
        if (result) {
          queryClient.setQueryData(queryKey, (previous: typeof result | undefined) => ({
            ...result, catalog: result.catalog ?? previous?.catalog,
          }))
        }
      } catch (e) {
        setRunError(e instanceof Error ? e.message : String(e))
      } finally {
        setRunning(false)
        void queryClient.invalidateQueries({ queryKey: [...environmentSyncKey, projectId ?? 'active', 'unified'] })
        queryClient.invalidateQueries({ queryKey: ['preflight', 'gate'] })
        void refreshUser()
      }
    },
    [onStep, queryClient, projectId, refreshUser],
  )

  const processes = useMemo(() => state.data?.processes ?? [], [state.data])
  const statusOf = useCallback((p: SyncProcessDto) => (running ? live[p.key]?.status : undefined) ?? p.status, [live, running])

  const total = processes.length
  const settled = processes.filter((p) => isSettled(statusOf(p))).length
  const fails = processes.filter((p) => statusOf(p) === 'Failed').length
  const busy = running || processes.some((p) => statusOf(p) === 'Running')
  const canContinue = !busy && !state.isError && !runError && total > 0 && fails === 0 && settled === total
  const envLoadError = runError ?? (state.isError ? 'Falha ao carregar o estado da sincronização.' : null)

  // ── Catalogo (.ai/ <-> banco) ─────────────────────────────────────────────
  const fallbackCatalog = useCatalogSyncStatus(projectId, projectReady && !operationRunning && !state.isLoading && !state.data?.catalog && !state.data?.catalogError, false)
  const catalog = state.data?.catalog || state.data?.catalogError ? {
    data: state.data.catalog ?? undefined, isLoading: state.isLoading, isFetching: state.isFetching, isError: state.isError || !!state.data?.catalogError,
  } : fallbackCatalog
  const runCatalog = useRunCatalogSync(projectId)
  const prune = usePruneCatalogSync(projectId)
  const [catalogResult, setCatalogResult] = useState<CatalogSyncRunResult | null>(null)
  const [catalogError, setCatalogError] = useState<string | null>(null)
  const catalogBusy = runCatalog.isPending || prune.isPending || operationRunning
  useEffect(() => { setLive({}); setRunError(null); setCatalogResult(null); setCatalogError(null) }, [projectId])

  const families = catalog.data?.families ?? []
  const driftTotal = families.reduce((sum, f) => sum + f.driftCount, 0)
  const catalogItems = families.reduce((sum, f) => sum + f.totalCount, 0)
  const repoAvailable = catalog.data?.repoAvailable ?? false
  const lastSync = [state.data?.updatedAt, catalog.data?.lastSynchronizedAt].filter((value): value is string => !!value).sort().at(-1)

  const executeCatalog = async (mode: 'dry-run' | 'prune') => {
    if (mode === 'prune' && !(await confirm({
      title: 'Remover órfãos',
      message:
        'Remove os itens que existem de um lado só (registro no banco sem arquivo, ou arquivo sem registro) e estão pendentes de remoção. É a única operação destrutiva do sincronizador.',
      confirmLabel: 'Remover',
      tone: 'danger',
      icon: 'fa-broom',
    })))
      return

    setCatalogError(null)
    setCatalogResult(null)
    if (mode !== 'dry-run') setOperationRunning(true)
    const selected = projectId
    try {
      const outcome = mode === 'prune'
        ? await prune.mutateAsync()
        : await runCatalog.mutateAsync({ mode })
      if (currentProject.current === selected) setCatalogResult(outcome)
      if (mode === 'prune') void queryClient.invalidateQueries({ queryKey: environmentSyncKey })
    } catch (err) {
      if (currentProject.current === selected) setCatalogError(describeCatalogError(err))
    } finally {
      setOperationRunning(false)
    }
  }

  const groups = syncGroups(processes, families, statusOf)
  const checking = !busy && !catalogBusy && (state.isLoading || catalog.isLoading)
  const verificationFailed = state.isError || catalog.isError
  const groupsWithDrift = groups.filter(g => (g.driftCount ?? 0) > 0)
  const allDrift = groupsWithDrift.reduce((sum, g) => sum + g.driftCount!, 0)
  const visibleTotal = groups.length
  const visibleSettled = groups.filter(g => g.driftCount === 0 && (!g.process || isSettled(statusOf(g.process)))).length
  const metrics = activeGroup ? processes.filter(process => process.key === activeGroup) : processes
  const progress = metrics.reduce((sum, process) => {
    const step = live[process.key]
    if (!step) return sum
    if (isSettled(step.status) || step.status === 'Failed') return sum + 1
    return sum + (step.itemTotal > 0 ? Math.min(step.itemIndex / step.itemTotal, 0.99) : 0)
  }, 0)
  const percent = Math.floor(100 * progress / Math.max(metrics.length, 1))
  const heroValue = running ? `${percent}%` : checking || verificationFailed || !repoAvailable || !visibleTotal || fails > 0 ? '—' : `${Math.round(visibleSettled / visibleTotal * 100)}%`
  const heroDelta = busy || catalogBusy ? 'sincronizando…' : verificationFailed || fails > 0 ? 'sincronização com pendências' : checking ? 'carregando…' : !repoAvailable ? 'repositório indisponível' : visibleSettled < visibleTotal ? 'sincronização pendente' : 'tudo sincronizado'
  const startSynchronization = async (key?: string) => {
    if ((!key || key === 'lessons-learned') && !(await confirm({
      title: key ? 'Sincronizar lições aprendidas' : 'Sincronizar tudo',
      message: 'A sincronização envia e recebe lições aprendidas. Se houver edições diferentes nos dois lados, as duas versões são preservadas.',
      confirmLabel: 'Sincronizar',
      tone: 'warn',
      icon: 'fa-arrows-rotate',
    }))) return
    setCatalogResult(null)
    setCatalogError(null)
    setOperationRunning(true)
    try { await runEnvironment(key) }
    finally { setOperationRunning(false) }
  }

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Sistema</li>
          <li>Sincronização</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Sincronização</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10 u-wrap">
            {isGlobalAdmin && <label className="fld">Projeto
              <PoSelect aria-label="Projeto da sincronizacao" value={projectId ?? ''} disabled={busy || catalogBusy} onChange={event => {
                const merged = new URLSearchParams(params)
                merged.set('projectId', event.target.value)
                setParams(merged, { replace: true })
              }}>
                {!projectId && <option value="">Selecione um projeto</option>}
                {(projects ?? []).filter(p => p.isActive).map(project => <option key={project.id} value={project.id}>{project.name}</option>)}
              </PoSelect>
            </label>}
            {catalog.data?.lastScannedAt && (
              <div className="page-head-meta">
                <i className="fa-solid fa-clock-rotate-left"></i>&nbsp;catálogo verificado em {fmtDateTime(catalog.data.lastScannedAt)}
              </div>
            )}
            {returnTo && (
              <PoButton
                type="button"
                className="btn-mini brand"
                disabled={!canContinue || checking || verificationFailed || !repoAvailable || driftTotal > 0 || catalogBusy}
                title={canContinue ? undefined : 'Conclua todos os grupos do ambiente para continuar'}
                onClick={() => navigate(returnTo, { replace: true })}
              >
                Continuar <i className="fa-solid fa-arrow-right"></i>
              </PoButton>
            )}
          </div>
        </div>
      </div>

      <div className="kpi-row">
        <KpiCard icon="fa-rotate" className="brand kpi-hero">
          <div className="stat-kicker">Sincronização</div>
          <div className="stat-value u-fs-40">{heroValue}</div>
          <div className="stat-delta">{heroDelta}</div>
        </KpiCard>

        <StatCard
          kicker="Grupos"
          value={String(visibleTotal)}
          sub={visibleTotal > 0 ? `${visibleSettled} em dia · ${visibleTotal - visibleSettled} pendentes` : 'nenhum grupo ainda'}
          icon="fa-layer-group"
        />

        <StatCard
          kicker="Última sincronização"
          value={lastSync ? fmtDate(lastSync) : '—'}
          sub={lastSync ? `às ${fmtTime(lastSync)}` : 'nunca sincronizado'}
          icon="fa-clock-rotate-left"
          iconColor="var(--wf-middle)"
        />

        <StatCard
          kicker="Falhas"
          value={String(fails)}
          sub={fails > 0 ? `${fails === 1 ? 'grupo' : 'grupos'} com erro` : 'nenhum grupo com erro'}
          icon="fa-xmark"
          iconColor="var(--st-failed)"
        />

        <StatCard
          kicker="Divergências"
          value={repoAvailable ? String(allDrift) : '—'}
          sub={!repoAvailable
            ? (catalog.isLoading ? 'carregando…' : 'repositório indisponível')
            : groupsWithDrift.length > 0
              ? `em ${groupsWithDrift.length} grupos`
              : 'catálogo alinhado'}
          icon="fa-triangle-exclamation"
          iconColor="var(--st-retry)"
        />

        <StatCard
          kicker="Itens no catálogo"
          value={repoAvailable ? String(catalogItems) : '—'}
          sub={repoAvailable ? `${families.length} ${families.length === 1 ? 'família' : 'famílias'}` : undefined}
          icon="fa-book"
          iconColor="var(--st-done)"
        />
      </div>

      <div className="panel" style={{ padding: 20 }}>
        <div className="u-row u-gap-8 u-wrap u-items-center">
          <PoButton className="btn-mini brand" disabled={busy || catalogBusy || checking || !projectReady || !repoAvailable} onClick={() => void startSynchronization()}>
            <i className={`fa-solid ${busy || catalogBusy ? 'fa-circle-notch fa-spin' : 'fa-rotate-right'}`}></i>{' '}
            {busy || catalogBusy ? 'Sincronizando…' : 'Sincronizar'}
          </PoButton>
          <PoButton className="btn-mini" disabled={busy || catalogBusy || checking || !repoAvailable} onClick={() => void executeCatalog('dry-run')}>Simular</PoButton>
          {isAdmin && <PoButton className="btn-mini" disabled={busy || catalogBusy || checking || !repoAvailable} onClick={() => void executeCatalog('prune')}>Remover órfãos</PoButton>}
        </div>
        <p className="muted">Expanda um grupo para consultar seus detalhes. Memórias ficam fora da sincronização; lições aprendidas são sincronizadas.</p>
        {envLoadError && <p role="alert" className="form-error">{envLoadError} <PoButton className="btn-mini" onClick={() => void state.refetch()}>Tentar novamente</PoButton></p>}
        {catalog.isError && <p role="alert" className="form-error">Não foi possível verificar o catálogo.</p>}
        {!catalog.isLoading && !repoAvailable && <p role="alert">Repositório indisponível para sincronização.</p>}
        {processes.filter(p => ['read-inputs', 'record'].includes(p.key) && statusOf(p) === 'Failed').map(p => <p key={p.key} role="alert" className="form-error">{p.displayName}: {live[p.key]?.error ?? p.error}</p>)}
        {groups.length === 0 && <p>{checking || state.isLoading || catalog.isLoading ? 'Carregando grupos…' : 'Nenhum grupo disponível.'}</p>}
        <SyncGroups key={projectId ?? 'active'} groups={groups} live={live} statusOf={statusOf} checking={!!checking} busy={busy || catalogBusy} onRun={key => void startSynchronization(key)} />
      </div>
      <CatalogSyncSection
        showFamilies={false}
        status={catalog.data}
        loading={catalog.isLoading || catalog.isFetching}
        busy={catalogBusy || busy}
        result={catalogResult}
        error={catalogError}
        onApply={() => void startSynchronization()}
        onDryRun={() => void executeCatalog('dry-run')}
      />
    </div>
  )
}
