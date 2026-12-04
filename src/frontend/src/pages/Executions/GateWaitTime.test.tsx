import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { ExecutionGateDto } from '../../types/api'
import { GateWaitTime } from './GateWaitTime'

const gate = { status: 'Decided', requestedAt: '2026-11-02T18:03:40Z', decidedAt: '2026-11-02T19:48:22Z' } as ExecutionGateDto

describe('tempo de aprovação', () => {
  it('distingue a espera de 1h44min42s do processamento do agente', () => {
    render(<GateWaitTime gate={gate} />)
    expect(screen.getByText(/1h 44min 42s/)).toHaveTextContent('não é tempo de processamento do agente')
  })
  it('expõe a inconsistência histórica sem fabricar uma duração', () => {
    render(<GateWaitTime gate={{ ...gate, decidedAt: '2026-11-02T18:03:36Z' }} />)
    expect(screen.getByRole('status')).toHaveTextContent('decisão anterior à solicitação')
    expect(screen.queryByText(/Espera de aprovação:/)).not.toBeInTheDocument()
  })
  it('preserva o aviso de relógio quando o backend normalizou a decisão', () => {
    render(<GateWaitTime gate={{ ...gate, decidedAt: gate.requestedAt, clockSkewAdjusted: true }} />)
    expect(screen.getByRole('status')).toHaveTextContent('Divergência de relógio')
    expect(screen.queryByText(/0min 0s/)).not.toBeInTheDocument()
  })
})
