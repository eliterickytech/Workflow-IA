export type AcceptancePlanDetails = {
  kind: 'acceptance-plan'
  scopeId: string
  criteria: { id: string; title: string; implemented: boolean; tasks?: string[] | null }[]
  agentName?: string
  noImpactReason?: string | null
}

export function acceptancePlanDetails(details?: string | null): AcceptancePlanDetails | null {
  try {
    const parsed = JSON.parse(details ?? 'null') as AcceptancePlanDetails | null
    return parsed?.kind === 'acceptance-plan' && typeof parsed.scopeId === 'string'
      && Array.isArray(parsed.criteria) && (parsed.criteria.length > 0 || !!parsed.noImpactReason?.trim())
      && parsed.criteria.every(c => typeof c.id === 'string' && typeof c.title === 'string' && typeof c.implemented === 'boolean')
      ? parsed : null
  } catch { return null }
}

export function defaultApprovedCriteria(plan: AcceptancePlanDetails): string[] {
  const implemented = plan.criteria.filter(c => c.implemented)
  return (implemented.length ? implemented : plan.criteria).map(c => c.id)
}

export function AcceptancePlanGate({ plan, selected, onChange, disabled }: {
  plan: AcceptancePlanDetails; selected: string[]; onChange: (ids: string[]) => void; disabled: boolean
}) {
  return <section className="stage-checklist" aria-label="Aprovação do plan.md">
    <p><b>Item 2 — Aprovação humana do plan.md</b></p>
    {plan.agentName && <p>Plano de {plan.agentName}</p>}
    {plan.noImpactReason && <p>Ausência de impacto neste repositório: {plan.noImpactReason}</p>}
    <p>Selecione os critérios que seguirão para desenvolvimento e conferência no item 3.
      Os demais continuam pendentes, fora do escopo desta aprovação.</p>
    <div className="u-col u-gap-8">{plan.criteria.map(criterion => <label key={criterion.id} className="u-row u-gap-8 u-items-center">
      <input type="checkbox" checked={selected.includes(criterion.id)} disabled={disabled}
        onChange={event => onChange(event.target.checked ? [...selected, criterion.id] : selected.filter(id => id !== criterion.id))} />
      <span>{criterion.title} <span className="muted">· {criterion.implemented ? 'Implementado' : 'Pendente'}</span>
        {criterion.tasks?.length ? <ul>{criterion.tasks.map((task, index) => <li key={index}>{task}</li>)}</ul> : null}</span>
    </label>)}</div>
    <p>{selected.length} de {plan.criteria.length} CAs no escopo aprovado.</p>
  </section>
}
