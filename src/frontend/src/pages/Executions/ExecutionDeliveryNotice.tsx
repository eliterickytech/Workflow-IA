import type { ExecutionDto } from '../../types/api'
import { PoBadge } from '../../components/po/Controls'
import { StatusBadge } from '../../components/widgets/Widgets'
import { deliveryIssue } from './executionDelivery'

export function ExecutionDeliveryNotice({ execution }: { execution: ExecutionDto }) {
  const issue = deliveryIssue(execution)
  if (!issue) return null
  return <div role="status" className="panel execution-delivery-notice u-mt-12">
    <b><i className="fa-solid fa-triangle-exclamation" aria-hidden="true" /> Entrega com pendências</b>
    <p>Os indicadores das etapas mostram as chamadas encerradas. Os critérios de aceite, a branch e a entrega precisam de evidência no checklist.</p>
    <pre>{issue}</pre>
  </div>
}

export function ExecutionStatusBadge({ execution }: { execution: ExecutionDto }) {
  return execution.status === 'Completed' && deliveryIssue(execution)
    ? <PoBadge className="badge" style={{ color: 'var(--fg1)', background: 'color-mix(in srgb, var(--st-retry) 16%, var(--card-bg))', border: '1px solid var(--st-retry)' }}>Encerrada com pendências</PoBadge>
    : <StatusBadge status={execution.status} isQueued={execution.isQueued} />
}
