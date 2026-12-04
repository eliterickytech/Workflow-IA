import { useMemo } from 'react'
import type { ExecutionDto } from '../../types/api'
import { verdictLabel } from '../../lib/i18n'

/**
 * Painel de iteracoes do loop de qualidade (RIC-131). Um step que voltou por
 * AJUSTAR tem varios ExecutionStepResult (um por volta), cada um com veredito e
 * feedback. Agrupa por step e lista as voltas em ordem.
 */
export function LoopIterationsPanel({ execution }: { execution: ExecutionDto }) {
  const looped = useMemo(() => {
    const byOrder = new Map<number, typeof execution.steps>()
    for (const s of execution.steps ?? []) {
      const list = byOrder.get(s.stepOrder) ?? []
      list.push(s)
      byOrder.set(s.stepOrder, list)
    }
    return [...byOrder.entries()]
      .filter(([, list]) => list.length > 1 || list.some((s) => s.verdict))
      .sort((a, b) => a[0] - b[0])
  }, [execution.steps])

  if (looped.length === 0) return null

  return (
    <div className="wf-loops">
      <div className="wf-loops-title">Iterações de loop</div>
      {looped.map(([order, list]) => (
        <div className="wf-loop" key={order}>
          <div className="wf-loop-head">
            <b>{list[0].agentName}</b>
            <small>{list.length} {list.length > 1 ? 'voltas' : 'volta'}</small>
          </div>
          {list
            .slice()
            .sort((a, b) => (a.completedAt ?? '') < (b.completedAt ?? '') ? -1 : 1)
            .map((s, i) => (
              <div className="wf-loop-round" key={i}>
                <span className={`wf-loop-verdict v-${(s.verdict ?? 'none').toLowerCase()}`}>
                  #{i + 1} {s.verdict ? verdictLabel(s.verdict) : '—'}
                </span>
                {s.feedback && <span className="wf-loop-fb">{s.feedback}</span>}
              </div>
            ))}
        </div>
      ))}
    </div>
  )
}
