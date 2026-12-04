import { PoBreadcrumb, PoInput, PoButton, PoSelect } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoActions } from '../../components/po/Actions'
import { useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { Panel } from '../../components/widgets/Widgets'
import { SideDrawer } from '../../components/ui/SideDrawer'
import { useAuditLogs } from '../../hooks/useAuditLogs'
import type { AuditLogDto } from '../../types/api'
import '../../styles/auditlogs.css'

type CatKey = 'auth' | 'crud' | 'workflow' | 'publish' | 'config' | 'security'
type ResultKey = 'success' | 'failure' | 'denied'
type ChannelKind = 'http' | 'cli' | null

const AL_CAT: Record<CatKey, { label: string; c: string; ic: string }> = {
  auth: { label: 'Autenticação', c: 'var(--wf-basic)', ic: 'fa-right-to-bracket' },
  crud: { label: 'CRUD', c: 'var(--tt-primary)', ic: 'fa-pen-to-square' },
  workflow: { label: 'Workflow', c: 'var(--wf-middle)', ic: 'fa-diagram-project' },
  publish: { label: 'Publicação', c: 'var(--st-done)', ic: 'fa-paper-plane' },
  config: { label: 'Configuração', c: 'var(--st-retry)', ic: 'fa-gear' },
  security: { label: 'Segurança', c: 'var(--st-failed)', ic: 'fa-shield-halved' },
} as const

const AL_RESULT: Record<ResultKey, { t: string; c: string }> = {
  success: { t: 'Sucesso', c: 'var(--st-done)' },
  failure: { t: 'Falha', c: 'var(--st-failed)' },
  denied: { t: 'Negado', c: 'var(--st-retry)' },
} as const

const CAT_KEYS = Object.keys(AL_CAT) as CatKey[]
const RESULT_KEYS = Object.keys(AL_RESULT) as ResultKey[]

const PAGE_SIZE = 25
/** Janela buscada no servidor (max do backend); o refino/paginacao e no cliente. */
const WINDOW_SIZE = 200

/** Deriva a categoria do evento a partir do `action`. Migrar para campo
 * dedicado quando o backend expor `category`. */
function deriveCategory(action: string): CatKey {
  const a = action.toLowerCase()
  if (a.includes('role') || a.includes('password') || a.includes('lockout') || a.includes('permission')) return 'security'
  if (a.startsWith('user.login') || a.startsWith('user.logout') || a.startsWith('auth') || a.startsWith('session') || a.startsWith('login')) return 'auth'
  if (a.includes('publish') || a.includes('approved') || a.startsWith('sdd.')) return 'publish'
  if (a.startsWith('execution.') || a.startsWith('step.') || a.startsWith('workflow.run')) return 'workflow'
  if (a.startsWith('mcp.') || a.startsWith('llm_provider') || a.startsWith('rag.') || a.includes('config') || a.includes('settings')) return 'config'
  return 'crud'
}

/** Deriva o resultado do evento a partir de `details` e do `action`. */
function deriveResult(action: string, details: Record<string, string>): ResultKey {
  const explicit = (details.result ?? details.status ?? details.resultado ?? '').toLowerCase()
  if (explicit) {
    if (explicit.includes('den') || explicit.includes('nega') || explicit.includes('forb')) return 'denied'
    if (explicit.includes('fail') || explicit.includes('falh') || explicit.includes('err')) return 'failure'
    if (explicit.includes('suc') || explicit === 'ok') return 'success'
  }
  const a = action.toLowerCase()
  if (a.includes('denied') || a.includes('lockout') || a.includes('forbidden') || a.includes('unauthorized')) return 'denied'
  const hint = `${details.motivo ?? ''} ${details.reason ?? ''} ${details.error ?? ''}`.toLowerCase()
  if (hint.includes('permiss') || hint.includes('denied') || hint.includes('nega')) return 'denied'
  if (a.includes('failed') || a.includes('error') || a.includes('rejected')) return 'failure'
  if (details.error || details.erro || details.stderr) return 'failure'
  return 'success'
}

/** Deriva o canal (HTTP x CLI) a partir de `details`. */
function deriveChannel(details: Record<string, string>): ChannelKind {
  const k = (details.channel ?? details.kind ?? details.canal ?? '').toLowerCase()
  if (k.includes('http') || k.includes('api') || k.includes('rest')) return 'http'
  if (k.includes('cli') || k.includes('terminal') || k.includes('command')) return 'cli'
  if (details.request !== undefined || details.response !== undefined) return 'http'
  if (details.prompt !== undefined || details.output !== undefined || details.stdout !== undefined) return 'cli'
  return null
}

interface AuditRow extends AuditLogDto {
  cat: CatKey
  result: ResultKey
  channel: ChannelKind
  actorRole: string | null
  tsFmt: string
}

const pad = (n: number) => String(n).padStart(2, '0')
function fmtTs(iso: string): string {
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return iso
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())} ${pad(d.getHours())}:${pad(d.getMinutes())}:${pad(d.getSeconds())}`
}

function enrich(e: AuditLogDto): AuditRow {
  const details = { ...e.details }
  for (const key of ['request', 'response', 'prompt', 'output', 'error'] as const) {
    if (e[key] != null) details[key] = e[key]
  }
  const category = e.category?.toLowerCase() as CatKey | undefined
  const result = e.result?.toLowerCase() as ResultKey | undefined
  const channel = e.channel?.toLowerCase()
  return {
    ...e,
    details,
    cat: category && CAT_KEYS.includes(category) ? category : deriveCategory(e.action),
    result: result && RESULT_KEYS.includes(result) ? result : deriveResult(e.action, details),
    channel: channel === 'http' || channel === 'cli' ? channel : deriveChannel(details),
    actorRole: e.actorRoles?.join(', ') || details.role || details.perfil || null,
    tsFmt: fmtTs(e.timestamp),
  }
}

type RangeKey = 'today' | '7d' | '30d' | 'custom'

/** Converte o periodo selecionado no limite inferior (ISO) enviado ao backend. */
function rangeFrom(range: RangeKey): string | undefined {
  const now = new Date()
  if (range === 'today') {
    const d = new Date(now.getFullYear(), now.getMonth(), now.getDate())
    return d.toISOString()
  }
  if (range === '7d') return new Date(now.getTime() - 7 * 864e5).toISOString()
  if (range === '30d') return new Date(now.getTime() - 30 * 864e5).toISOString()
  return undefined
}

const todayKey = () => {
  const n = new Date()
  return `${n.getFullYear()}-${pad(n.getMonth() + 1)}-${pad(n.getDate())}`
}

/** Pretty-printer recursivo de JSON, portado do prototipo. */
function AlJson({ value, level = 0 }: { value: unknown; level?: number }) {
  if (value === null || value === undefined) return <span className="jsn-null">null</span>
  if (typeof value === 'boolean') return <span className="jsn-bool">{String(value)}</span>
  if (typeof value === 'number') return <span className="jsn-num">{value}</span>
  if (typeof value === 'string') return <span className="jsn-str">"{value}"</span>
  if (Array.isArray(value)) {
    return (
      <>
        [
        {value.map((v, i) => (
          <div className="jsn-line" key={i} style={{ paddingLeft: (level + 1) * 14 }}>
            <AlJson value={v} level={level + 1} />
            {i < value.length - 1 ? ',' : ''}
          </div>
        ))}
        <div style={{ paddingLeft: level * 14 }}>]</div>
      </>
    )
  }
  const obj = value as Record<string, unknown>
  const keys = Object.keys(obj)
  return (
    <>
      {'{'}
      {keys.map((k, i) => (
        <div className="jsn-line" key={k} style={{ paddingLeft: (level + 1) * 14 }}>
          <span className="jsn-key">{k}</span>: <AlJson value={obj[k]} level={level + 1} />
          {i < keys.length - 1 ? ',' : ''}
        </div>
      ))}
      <div style={{ paddingLeft: level * 14 }}>{'}'}</div>
    </>
  )
}

/** Renderiza um trecho de payload: tenta interpretar como JSON e formata; caso
 * contrario, mostra o texto puro. */
function PayloadBlock({ label, icon, raw, tone }: { label: string; icon: string; raw?: string; tone?: 'err' }) {
  if (raw === undefined || raw === null || raw === '') return null
  let parsed: unknown = null
  let isJson = false
  try {
    const trimmed = raw.trim()
    if (trimmed.startsWith('{') || trimmed.startsWith('[')) {
      parsed = JSON.parse(trimmed)
      isJson = true
    }
  } catch {
    isJson = false
  }
  return (
    <div className={`al-pay${tone === 'err' ? ' err' : ''}`}>
      <div className="al-pay-h">
        <i className={`fa-solid ${icon}`}></i> {label}
      </div>
      {isJson ? (
        <pre className="al-json al-pay-body">
          <AlJson value={parsed} />
        </pre>
      ) : (
        <pre className="al-pay-body al-pay-text">{raw}</pre>
      )}
    </div>
  )
}

/** Painel de payload do evento conforme o canal (HTTP request/response ou CLI
 * prompt/saida) e, quando houver, o erro em destaque. */
function EventPayload({ row }: { row: AuditRow }) {
  const d = row.details
  const errRaw = d.error ?? d.erro ?? d.stderr
  const hasErr = row.result !== 'success' || errRaw !== undefined

  if (row.channel === 'http') {
    return (
      <div className="al-pays">
        <PayloadBlock label="Request" icon="fa-arrow-up-from-bracket" raw={d.request} />
        <PayloadBlock label="Response" icon="fa-download" raw={d.response} />
        {hasErr && <PayloadBlock label="Erro" icon="fa-triangle-exclamation" raw={errRaw ?? d.response} tone="err" />}
      </div>
    )
  }
  if (row.channel === 'cli') {
    return (
      <div className="al-pays">
        <PayloadBlock label="Prompt de entrada" icon="fa-terminal" raw={d.prompt} />
        <PayloadBlock label="Saída" icon="fa-download" raw={d.output ?? d.stdout} />
        {hasErr && <PayloadBlock label="Erro" icon="fa-triangle-exclamation" raw={errRaw ?? d.output ?? d.stdout} tone="err" />}
      </div>
    )
  }
  if (hasErr && errRaw !== undefined) {
    return (
      <div className="al-pays">
        <PayloadBlock label="Erro" icon="fa-triangle-exclamation" raw={errRaw} tone="err" />
      </div>
    )
  }
  return null
}

/**
 * Audit Logs (Trilha de Auditoria) - trilha READ-ONLY, sem edicao ou exclusao.
 * Lista os eventos auditados do portal com KPIs, busca, filtros, export CSV e um
 * drawer de detalhe que mostra o payload conforme o canal (HTTP request/response
 * ou CLI prompt/saida) e, em caso de erro, o erro detalhado. Fiel ao prototipo.
 */
export function AuditLogsPage() {
  const [q, setQ] = useState('')
  const [cat, setCat] = useState<CatKey | 'all'>('all')
  const [actor, setActor] = useState('all')
  const [res, setRes] = useState<ResultKey | 'all'>('all')
  const [range, setRange] = useState<RangeKey>('7d')
  const [page, setPage] = useState(1)
  const [sel, setSel] = useState<AuditRow | null>(null)

  const { data, isLoading, isFetching } = useAuditLogs({
    from: rangeFrom(range),
    page: 1,
    pageSize: WINDOW_SIZE,
  })

  const all = useMemo(() => (data?.items ?? []).map(enrich), [data])
  const actors = useMemo(() => [...new Set(all.map((l) => l.actorEmail).filter(Boolean))], [all])

  const rows = useMemo(
    () =>
      all.filter((l) => {
        if (cat !== 'all' && l.cat !== cat) return false
        if (actor !== 'all' && l.actorEmail !== actor) return false
        if (res !== 'all' && l.result !== res) return false
        const s = q.trim().toLowerCase()
        if (s && !(l.action + l.actorEmail + (l.targetLabel ?? l.targetEmail ?? l.targetId ?? l.targetUserId ?? '') + (l.originIssueKey ?? '') + (l.path ?? '') + l.id).toLowerCase().includes(s)) return false
        return true
      }),
    [all, q, cat, actor, res],
  )

  const kpis = useMemo(() => {
    const tk = todayKey()
    return {
      total: all.filter((l) => l.tsFmt.startsWith(tk)).length,
      fails: all.filter((l) => l.result === 'failure').length,
      denied: all.filter((l) => l.result === 'denied').length,
      sensitive: all.filter((l) => l.cat === 'security' || l.action.includes('role') || l.action.includes('password')).length,
    }
  }, [all])

  const totalPages = Math.max(1, Math.ceil(rows.length / PAGE_SIZE))
  const safePage = Math.min(page, totalPages)
  const pageRows = rows.slice((safePage - 1) * PAGE_SIZE, safePage * PAGE_SIZE)

  const hasFilter = q !== '' || cat !== 'all' || actor !== 'all' || res !== 'all'
  const clear = () => {
    setQ('')
    setCat('all')
    setActor('all')
    setRes('all')
    setPage(1)
  }

  const exportCsv = () => {
    const head = ['timestamp', 'actor', 'perfil', 'categoria', 'action', 'target', 'resultado', 'origem', 'details']
    const esc = (v: unknown) => '"' + String(v).replace(/"/g, '""') + '"'
    const csv = [
      head.join(','),
      ...rows.map((l) =>
        [
          l.tsFmt,
          l.actorEmail,
          l.actorRole ?? '',
          AL_CAT[l.cat].label,
          l.action,
          l.targetLabel ?? l.targetEmail ?? l.targetId ?? l.targetUserId ?? '',
          AL_RESULT[l.result].t,
          l.originIssueKey ?? '',
          JSON.stringify(l.details ?? {}),
        ]
          .map(esc)
          .join(','),
      ),
    ].join('\n')
    const url = URL.createObjectURL(new Blob(['﻿' + csv], { type: 'text/csv;charset=utf-8' }))
    const a = document.createElement('a')
    a.href = url
    a.download = `audit_logs_${range}.csv`
    a.click()
    setTimeout(() => URL.revokeObjectURL(url), 1000)
  }

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>Auditoria</li>
          <li className="mono">audit_logs</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Audit Logs</h1>
          <span className="ro-tag">
            <i className="fa-solid fa-lock"></i> read-only · sem edição ou exclusão
          </span>
        </div>
        <p className="page-sub">
          Trilha imutável de tudo que acontece no portal — login, alterações de cadastro, ciclo de vida dos workflows,
          publicações no tracker e mudanças de configuração.
        </p>
      </div>

      <div className="al-kpis">
        <div className="al-kpi">
          <small><i className="fa-solid fa-calendar-day" aria-hidden="true" /> Eventos hoje</small>
          <b>{kpis.total}</b>
          <span className="al-kpi-ft">
            <i className="fa-solid fa-clock-rotate-left"></i> últimas 24 h
          </span>
        </div>
        <div className="al-kpi">
          <small><i className="fa-solid fa-circle-xmark" aria-hidden="true" /> Falhas</small>
          <b style={{ color: 'var(--st-failed)' }}>{kpis.fails}</b>
          <span className="al-kpi-ft">erros de execução e login</span>
        </div>
        <div className="al-kpi">
          <small><i className="fa-solid fa-lock" aria-hidden="true" /> Acessos negados</small>
          <b style={{ color: 'var(--st-retry)' }}>{kpis.denied}</b>
          <span className="al-kpi-ft">permissão ou lockout</span>
        </div>
        <div className="al-kpi">
          <small><i className="fa-solid fa-shield-halved" aria-hidden="true" /> Ações sensíveis</small>
          <b>{kpis.sensitive}</b>
          <span className="al-kpi-ft">segurança, roles e senhas</span>
        </div>
      </div>

      <Panel
        title="Eventos"
        sub={
          isFetching && !isLoading
            ? '· atualizando…'
            : `· ${rows.length} de ${all.length} registros`
        }
        actions={
          <div className="crud-filters">
            <div className="crud-search">
              <i className="fa-solid fa-magnifying-glass"></i>
              <PoInput
                placeholder="Buscar action, actor ou target…"
                value={q}
                onChange={(e) => {
                  setQ(e.target.value)
                  setPage(1)
                }}
                aria-label="Buscar nos logs"
              />
            </div>
            <PoButton className="btn-mini ghost" onClick={exportCsv} disabled={!rows.length}>
              <i className="fa-solid fa-file-csv"></i> Export CSV
            </PoButton>
          </div>
        }
      >
        <div className="al-filters">
          <div className="fld">
            <label>Período</label>
            <PoSelect
              className="ctl"
              value={range}
              onChange={(e) => {
                setRange(e.target.value as RangeKey)
                setPage(1)
              }}
            >
              <option value="today">Hoje</option>
              <option value="7d">Últimos 7 dias</option>
              <option value="30d">Últimos 30 dias</option>
              <option value="custom">Todos</option>
            </PoSelect>
          </div>
          <div className="fld">
            <label>Categoria</label>
            <PoSelect
              className="ctl"
              value={cat}
              onChange={(e) => {
                setCat(e.target.value as CatKey | 'all')
                setPage(1)
              }}
            >
              <option value="all">Todas</option>
              {CAT_KEYS.map((k) => (
                <option key={k} value={k}>
                  {AL_CAT[k].label}
                </option>
              ))}
            </PoSelect>
          </div>
          <div className="fld">
            <label>Actor</label>
            <PoSelect
              className="ctl"
              value={actor}
              onChange={(e) => {
                setActor(e.target.value)
                setPage(1)
              }}
            >
              <option value="all">Todos</option>
              {actors.map((a) => (
                <option key={a} value={a}>
                  {a}
                </option>
              ))}
            </PoSelect>
          </div>
          <div className="fld">
            <label>Resultado</label>
            <PoSelect
              className="ctl"
              value={res}
              onChange={(e) => {
                setRes(e.target.value as ResultKey | 'all')
                setPage(1)
              }}
            >
              <option value="all">Todos</option>
              {RESULT_KEYS.map((k) => (
                <option key={k} value={k}>
                  {AL_RESULT[k].t}
                </option>
              ))}
            </PoSelect>
          </div>
          {hasFilter && (
            <PoButton className="btn-mini ghost al-clear" onClick={clear}>
              <i className="fa-solid fa-xmark"></i> Limpar
            </PoButton>
          )}
        </div>

        <div className="table-wrap">
          <PoTable className="rt-table al-table">
            <thead>
              <tr>
                <th>Timestamp</th>
                <th>Actor</th>
                <th>Action</th>
                <th>Target</th>
                <th>Origem</th>
                <th>Resultado</th>
                <th className="ta-r">Detalhes</th>
              </tr>
            </thead>
            <tbody>
              {isLoading && (
                <tr>
                  <td colSpan={7} className="al-empty">
                    Carregando…
                  </td>
                </tr>
              )}
              {!isLoading &&
                pageRows.map((l) => {
                  const c = AL_CAT[l.cat]
                  const r = AL_RESULT[l.result]
                  return (
                    <tr key={l.id} className={sel?.id === l.id ? 'is-sel' : ''}>
                      <td className="mono al-ts">{l.tsFmt}</td>
                      <td>
                        <div className="al-actor">
                          <b>{l.actorEmail || l.actorUserId}</b>
                          {l.actorRole && <small>{l.actorRole}</small>}
                        </div>
                      </td>
                      <td>
                        <span className="al-cat" style={{ '--ac': c.c } as React.CSSProperties}>
                          <i className={`fa-solid ${c.ic}`}></i>
                          {c.label}
                        </span>
                        <div className="mono al-action">{l.path ? `${l.method ?? 'HTTP'} ${l.path}` : l.action}</div>
                      </td>
                      <td className="mono al-target">{l.targetLabel ?? l.targetEmail ?? l.targetId ?? l.targetUserId ?? '—'}</td>
                      <td className="mono muted">{l.originExecutionId ? <Link to={`/executions/${l.originExecutionId}`}>{l.originIssueKey || 'Ver execução'}</Link> : l.originIssueKey || 'Não identificada'}</td>
                      <td>
                        <span className="al-res" style={{ '--rc': r.c } as React.CSSProperties}>
                          <i className="fa-solid fa-circle"></i>
                          {r.t}
                        </span>
                      </td>
                      <td className="ta-r">
                        <PoActions className="row-actions">
                          <PoButton title="Ver detalhes" aria-label={`Ver detalhes de ${l.action}`} onClick={() => setSel(l)}>
                            <i className="fa-solid fa-eye"></i>
                          </PoButton>
                        </PoActions>
                      </td>
                    </tr>
                  )
                })}
              {!isLoading && !rows.length && (
                <tr>
                  <td colSpan={7} className="al-empty">
                    Nenhum registro encontrado.
                  </td>
                </tr>
              )}
            </tbody>
          </PoTable>
        </div>

        <div className="crud-pager">
          <span className="muted">
            Página {safePage} de {totalPages} · {rows.length} registros
          </span>
          <div className="pager-ctrls">
            <PoButton disabled={safePage <= 1} onClick={() => setPage((p) => Math.max(1, p - 1))} aria-label="Página anterior">
              <i className="fa-solid fa-chevron-left"></i>
            </PoButton>
            <PoButton className="active">{safePage}</PoButton>
            <PoButton disabled={safePage >= totalPages} onClick={() => setPage((p) => p + 1)} aria-label="Próxima página">
              <i className="fa-solid fa-chevron-right"></i>
            </PoButton>
          </div>
        </div>
      </Panel>

      {sel && (
        <SideDrawer
          ariaLabel={`Detalhes do evento ${sel.action}`}
          onClose={() => setSel(null)}
          head={
            <>
              <span className="kb-doc-ic" style={{ '--tc': AL_CAT[sel.cat].c } as React.CSSProperties}>
                <i className={`fa-solid ${AL_CAT[sel.cat].ic}`}></i>
              </span>
              <div className="drawer-head-meta">
                <b>{sel.action}</b>
                <small className="al-drawer-title mono">
                  {sel.id} · {sel.tsFmt}
                </small>
              </div>
            </>
          }
        >

          <div className="kb-doc-stats">
            <span>
              <small>Actor</small>
              <b>{sel.actorEmail || sel.actorUserId}</b>
            </span>
            <span>
              <small>Perfil</small>
              <b>{sel.actorRole ?? '—'}</b>
            </span>
            <span>
              <small>Target</small>
              <b className="mono">{sel.targetLabel ?? sel.targetEmail ?? sel.targetId ?? sel.targetUserId ?? '—'}</b>
            </span>
            <span>
              <small>Resultado</small>
              <b style={{ color: AL_RESULT[sel.result].c }}>{AL_RESULT[sel.result].t}</b>
            </span>
            <span>
              <small>Origem</small>
              <b>{sel.originExecutionId ? <Link to={`/executions/${sel.originExecutionId}`}>{sel.originIssueKey || 'Ver execução'}</Link> : sel.originIssueKey || 'Não identificada'}</b>
              {sel.originIssueTitle && <small>{sel.originIssueTitle}</small>}
            </span>
            {sel.channel && (
              <span>
                <small>Canal</small>
                <b>{sel.channel === 'http' ? 'API / HTTP' : 'CLI'}</b>
              </span>
            )}
          </div>

          <div className="drawer-scroll">
            {sel.path && <p className="mono">{sel.method} {sel.path}{sel.queryString}</p>}
            {sel.statusCode != null && <p>HTTP {sel.statusCode} · {sel.durationMs ?? '—'} ms</p>}
            <p>IP: {sel.ipAddress || '—'} · Entidade: {sel.targetType || '—'} · ID: {sel.targetId || sel.targetUserId || '—'}</p>
            <EventPayload row={sel} />

            <div className="al-drawer-sub">
              <i className="fa-solid fa-code"></i> details {'{}'}
            </div>
            <pre className="al-json al-drawer-body">
              <AlJson value={sel.details ?? {}} />
            </pre>
          </div>

          <div className="cfg-note">
            <i className="fa-solid fa-lock"></i> Registro imutável — auditoria não permite edição nem exclusão.
          </div>
        </SideDrawer>
      )}
    </div>
  )
}
