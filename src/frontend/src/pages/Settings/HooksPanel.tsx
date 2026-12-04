import { PoBreadcrumb, PoButtonGroup, PoButton } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoActions } from '../../components/po/Actions'
// HooksPanel — painel de efetividade dos hooks do harness (RIC-51 / HOOKS-2), do PROJETO ATIVO.
// Agregado por hook: disparos, ok/warns/blocks, duracao media, ultimo disparo. Faz left-join com
// os hooks em uso (hookCatalog) para mostrar quem NUNCA dispara (candidato a remocao). A acao
// Visualizar abre o que o hook faz, quando roda e um exemplo: o nome sozinho nao diz nada.
// KPIs no mesmo formato do Painel Workflow; todos respeitam o filtro de grupo.
import { useMemo, useState } from 'react'
import { KpiCard, Panel, StatCard } from '../../components/widgets/Widgets'
import { BackButton } from '../../components/widgets/BackButton'
import { Modal } from '../../components/ui/Modal'
import { Gauge, Sparkline } from '../../components/charts/Charts'
import { useHookStats } from '../../hooks/useHookStats'
import type { HookStatDto } from '../../hooks/useHookStats'
import { ACTIVE_HOOKS, HOOK_CATALOG } from './hookCatalog'
import type { HookGroup } from './hookCatalog'

const DAY_OPTIONS = [7, 30, 90]
const GROUP_OPTIONS: Array<HookGroup | 'Todos'> = ['Todos', 'Proteção', 'Orquestração', 'Contexto da sessão']

function emptyStat(hookName: string): HookStatDto {
  return { hookName, fires: 0, oks: 0, warns: 0, blocks: 0, avgDurationMs: 0, lastFireAt: null, activityFires: 0, perActivity: 0 }
}

const fmtNum = (v: number, digits: number) =>
  v.toLocaleString('pt-BR', { minimumFractionDigits: digits, maximumFractionDigits: digits })

/** Duracao em segundos; hook costuma rodar em milissegundos, entao abaixo de 0,01 s nao vira "0,00 s". */
function fmtSeconds(ms: number) {
  const s = ms / 1000
  return s > 0 && s < 0.01 ? '< 0,01 s' : `${fmtNum(s, 2)} s`
}

function HookInfoModal({ hookName, onClose }: { hookName: string; onClose: () => void }) {
  const info = HOOK_CATALOG[hookName]
  return (
    <Modal title={info?.title ?? hookName} icon="fa-circle-info" width="w-620" onClose={onClose} closeOnScrim>
      <div className="u-col u-gap-14">
        <div className="u-row u-gap-8 u-wrap u-items-center">
          <code className="mono">{hookName}</code>
          {info && <span className="badge">{info.group}</span>}
          {info && <span className={`badge ${info.effect === 'Bloqueia' ? 'warn' : 'ok'}`}>{info.effect}</span>}
        </div>

        {!info && <p className="muted">Hook sem descrição no catálogo.</p>}

        {info?.removed && (
          <div className="modal-warn u-fs-12">
            <i className="fa-solid fa-triangle-exclamation"></i>&nbsp;{info.removed}
          </div>
        )}

        {info && (
          <>
            <div>
              <label className="form-label">O que faz</label>
              <p style={{ margin: 0 }}>{info.description}</p>
            </div>
            <div>
              <label className="form-label">Quando é usado</label>
              <p style={{ margin: 0 }}>{info.when}</p>
            </div>
            <div>
              <label className="form-label">Exemplo</label>
              <p style={{ margin: 0 }}>{info.example}</p>
            </div>
          </>
        )}
      </div>
    </Modal>
  )
}

export function HooksPanel({ onBack }: { onBack: () => void }) {
  const [days, setDays] = useState(30)
  const [infoHook, setInfoHook] = useState<string | null>(null)
  const [group, setGroup] = useState<HookGroup | 'Todos'>('Todos')
  const { data, isLoading, isError } = useHookStats(days)

  const rows = useMemo(() => {
    const byName = new Map<string, HookStatDto>()
    ;(data?.hooks ?? []).forEach((h) => byName.set(h.hookName, h))
    // hooks em uso + qualquer outro que apareca nas stats (removido, mas ainda no historico)
    const names = new Set<string>([...ACTIVE_HOOKS, ...byName.keys()])
    const merged = [...names]
      .filter((n) => group === 'Todos' || HOOK_CATALOG[n]?.group === group)
      .map((n) => byName.get(n) ?? emptyStat(n))
    // fired primeiro (por blocks+warns, depois fires); nunca-disparou por ultimo
    return merged.sort((a, b) => {
      const af = a.fires > 0 ? 1 : 0
      const bf = b.fires > 0 ? 1 : 0
      if (af !== bf) return bf - af
      if (b.blocks + b.warns !== a.blocks + a.warns) return (b.blocks + b.warns) - (a.blocks + a.warns)
      return b.fires - a.fires
    })
  }, [data, group])

  // Tudo sai das linhas ja filtradas pelo grupo: com "Todos", bate com o total do projeto.
  const totals = useMemo(() => {
    const sum = (pick: (h: HookStatDto) => number) => rows.reduce((s, h) => s + pick(h), 0)
    const daily = new Array<number>(days).fill(0)
    rows.forEach((h) => (h.daily ?? []).forEach((c, i) => { if (i < days) daily[i] += c }))
    const activities = data?.totalActivities ?? 0
    const fires = sum((h) => h.fires)
    const oks = sum((h) => h.oks)
    return {
      fires,
      oks,
      blocks: sum((h) => h.blocks),
      warns: sum((h) => h.warns),
      never: rows.filter((r) => r.fires === 0 && !HOOK_CATALOG[r.hookName]?.removed).length,
      activities,
      perActivity: activities > 0 ? sum((h) => h.activityFires) / activities : 0,
      okPct: fires > 0 ? Math.round((100 * oks) / fires) : 0,
      daily,
    }
  }, [data, rows, days])

  const scope = group === 'Todos' ? 'projeto ativo' : group

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Sistema</li>
          <li className="u-pointer" onClick={onBack}>Configuração de sistema</li>
          <li>Efetividade dos hooks</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Efetividade dos hooks</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10 u-wrap">
            <PoButtonGroup className="u-row u-gap-6" role="group" aria-label="Filtrar por grupo">
              {GROUP_OPTIONS.map((g) => (
                <PoButton
                  key={g}
                  type="button"
                  className={`chip${group === g ? ' chip-on' : ''}`}
                  onClick={() => setGroup(g)}
                >
                  {group === g && <i className="fa-solid fa-check"></i>} {g}
                </PoButton>
              ))}
            </PoButtonGroup>
            <PoButtonGroup className="u-row u-gap-6" role="group" aria-label="Período">
              {DAY_OPTIONS.map((d) => (
                <PoButton
                  key={d}
                  type="button"
                  className={`chip${days === d ? ' chip-on' : ''}`}
                  onClick={() => setDays(d)}
                >
                  {days === d && <i className="fa-solid fa-check"></i>} {d}d
                </PoButton>
              ))}
            </PoButtonGroup>
            <BackButton label="Voltar" />
          </div>
        </div>
      </div>

      <div className="kpi-row">
        <KpiCard icon="fa-bolt" className="brand kpi-hero">
          <div className="stat-kicker">Disparos · {days}d</div>
          <div className="stat-value u-fs-40">{totals.fires}</div>
          <div className="stat-delta">{scope} · últimos {days} dias</div>
        </KpiCard>

        <StatCard kicker="Bloqueios" value={String(totals.blocks)} sub="ações barradas por um guardrail" icon="fa-ban" iconColor="var(--st-failed)" />

        <StatCard kicker="Avisos" value={String(totals.warns)} sub="ações que seguiram com alerta" icon="fa-triangle-exclamation" iconColor="var(--st-retry)" />

        <StatCard kicker="Nunca dispararam" value={String(totals.never)} sub="hooks em uso sem disparo" icon="fa-moon" iconColor="var(--st-cancel)" />

        <StatCard kicker="Disparos por atividade" value={fmtNum(totals.perActivity, 1)} sub={`média em ${totals.activities} ${totals.activities === 1 ? 'atividade' : 'atividades'}`} icon="fa-stopwatch" iconColor="var(--wf-middle)">
          {totals.fires > 0 && (
            <div className="kpi-spark sm">
              <Sparkline data={totals.daily.length === 1 ? [0, totals.daily[0]] : totals.daily} color="var(--wf-middle)" w={130} h={28} />
            </div>
          )}
        </StatCard>

        <KpiCard icon="fa-chart-pie" iconColor="var(--st-done)" className="kpi-donut">
          <div className="stat-kicker">Taxa de OK · {scope}</div>
          <div className="kpi-donut-row">
            <div className="gauge-wrap">
              <Gauge value={totals.okPct} size={84} thickness={11} color="var(--st-done)" />
              <div className="gauge-center">
                <b>{totals.okPct}%</b>
              </div>
            </div>
            <div className="kpi-donut-meta">
              <div>
                <b className="u-t-done">{totals.oks}</b>
                <small>ok</small>
              </div>
              <div>
                <b className="u-t-retry">{totals.warns}</b>
                <small>avisos</small>
              </div>
              <div>
                <b className="u-t-failed">{totals.blocks}</b>
                <small>bloqueios</small>
              </div>
            </div>
          </div>
        </KpiCard>
      </div>

      <Panel title="Por hook" sub={`· ${scope} · últimos ${days} dias`}>
        {isLoading && <div className="u-empty-cell">Carregando…</div>}
        {isError && <div className="u-empty-cell u-t-failed">Não foi possível carregar as métricas. A API está no ar?</div>}
        {!isLoading && !isError && (
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Hook</th>
                  <th>Grupo</th>
                  <th className="ta-r">Disparos</th>
                  <th className="ta-r">OK</th>
                  <th className="ta-r">Avisos</th>
                  <th className="ta-r">Bloqueios</th>
                  <th className="ta-r" title="Disparos dentro de atividade ÷ atividades do projeto no período">Por atividade</th>
                  <th className="ta-r">Duração média</th>
                  <th>Último disparo</th>
                  <th className="ta-r">Ações</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((h) => {
                  const info = HOOK_CATALOG[h.hookName]
                  const never = h.fires === 0
                  return (
                    <tr key={h.hookName} className={never && !info?.removed ? 'row-warn' : undefined}>
                      <td>
                        <span className="u-row u-items-center u-gap-6">
                          <span className="mono">{h.hookName}</span>
                          {info?.removed && <span className="badge">removido</span>}
                        </span>
                        {info && <div className="muted u-fs-12">{info.title}</div>}
                      </td>
                      <td className="muted u-fs-12">{info?.group ?? '—'}</td>
                      <td className="ta-r">{h.fires}</td>
                      <td className="ta-r muted">{h.oks}</td>
                      <td className="ta-r">{h.warns > 0 ? <span className="u-t-retry">{h.warns}</span> : <span className="muted">0</span>}</td>
                      <td className="ta-r">{h.blocks > 0 ? <span className="u-t-failed">{h.blocks}</span> : <span className="muted">0</span>}</td>
                      <td className="ta-r" title={`${h.activityFires} disparo(s) dentro de atividade`}>
                        {h.activityFires > 0 ? fmtNum(h.perActivity, 2) : <span className="muted">—</span>}
                      </td>
                      <td className="ta-r muted">{h.fires > 0 ? fmtSeconds(h.avgDurationMs) : '—'}</td>
                      <td className="muted u-fs-12">
                        {never
                          ? <span className="u-italic">nunca disparou · candidato a remoção</span>
                          : new Date(h.lastFireAt!).toLocaleString('pt-BR')}
                      </td>
                      <td className="ta-r">
                        <PoActions className="row-actions">
                          <PoButton
                            type="button"
                            title="Visualizar"
                            aria-label={`Visualizar o hook ${h.hookName}`}
                            onClick={() => setInfoHook(h.hookName)}
                          >
                            <i className="fa-solid fa-eye"></i>
                          </PoButton>
                        </PoActions>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </PoTable>
          </div>
        )}
        <div className="form-hint" style={{ marginTop: 10 }}>
          <i className="fa-solid fa-circle-info"></i> Telemetria emitida por cada hook nas sessões do projeto ativo.
          Hooks que nunca disparam são candidatos a remoção; quem mais bloqueia ou avisa aparece no topo.
          &quot;Por atividade&quot; é a média de disparos do hook em cada atividade do projeto no período.
        </div>
      </Panel>

      {infoHook && <HookInfoModal hookName={infoHook} onClose={() => setInfoHook(null)} />}
    </div>
  )
}
