import { useEffect, useState } from 'react'
import type { ExecutionGateDto } from '../../types/api'

export function GateWaitTime({ gate }: { gate: ExecutionGateDto }) {
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    if (gate.status !== 'Pending') return
    const timer = window.setInterval(() => setNow(Date.now()), 1_000)
    return () => window.clearInterval(timer)
  }, [gate.status])
  const end = gate.decidedAt ? Date.parse(gate.decidedAt) : gate.status === 'Pending' ? now : NaN
  const delta = end - Date.parse(gate.requestedAt)
  if (gate.clockSkewAdjusted) return <small role="status">Divergência de relógio registrada na decisão. Tempo de espera indisponível.</small>
  if (!Number.isFinite(delta)) return <small>Tempo de espera de aprovação indisponível.</small>
  if (delta < 0) return <small role="status">Inconsistência temporal: decisão anterior à solicitação. Tempo de espera indisponível.</small>
  const seconds = Math.floor(delta / 1_000)
  const hours = Math.floor(seconds / 3_600)
  const minutes = Math.floor(seconds % 3_600 / 60)
  const duration = `${hours ? `${hours}h ` : ''}${minutes}min ${seconds % 60}s`
  return <small className="muted">Espera de aprovação: {duration} · não é tempo de processamento do agente.</small>
}
