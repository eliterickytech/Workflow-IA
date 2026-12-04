import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import type { ExecutionDto } from '../../types/api'
import { ExecutionDeliveryNotice, ExecutionStatusBadge } from './ExecutionDeliveryNotice'
import { deliveryIssue } from './executionDelivery'

const execution = (overrides: Partial<ExecutionDto> = {}): ExecutionDto => ({
  id: '9216d5dd', workflowId: 'basic-backend', status: 'Completed', context: '', projects: [],
  steps: [], stepRuns: [], totalTokens: 605428, totalCostUsd: 0,
  startedAt: '2026-11-02T17:59:55Z', duration: '01:51:43', ...overrides,
})

describe('entrega da execucao', () => {
  afterEach(cleanup)
  it('explica o checklist pendente mesmo quando o historico diz concluida', () => {
    const data = execution({ actions: [{ actionId: 'verify', actionType: 'checklist.verify', target: 'DRHOPERACAO-919',
      status: 'Failed', error: '8 itens pendentes', startedAt: '', completedAt: '' }] })
    render(<><ExecutionDeliveryNotice execution={data} /><ExecutionStatusBadge execution={data} /></>)
    expect(screen.getByRole('status')).toHaveTextContent('8 itens pendentes')
    expect(screen.getByText('Encerrada com pendências')).toBeInTheDocument()
    expect(data.status).toBe('Completed')
  })
  it('reconhece o parecer ajustar sem presumir aceite pelo fim da chamada', () => {
    expect(deliveryIssue(execution({ steps: [{ stepId: 'po', agentId: 'po', agentName: 'ProductOwnerFinal',
      stepOrder: 5, tokensUsed: 419343, costUsd: 0, fields: { parecer: ['ajustar'] } }] }))).toContain('ProductOwnerFinal')
  })
  it('considera o resultado mais recente de cada agente apos correcao', () => {
    const step = { stepId: 'dev', agentId: 'dev', agentName: 'ExpertDeveloper', stepOrder: 4, tokensUsed: 0, costUsd: 0 }
    expect(deliveryIssue(execution({ steps: [{ ...step, fields: { entrega_status: ['bloqueado'] } },
      { ...step, fields: { entrega_status: ['aberto'] } }] }))).toBeNull()
  })
  it('nao cria aviso para uma entrega sem pendencias registradas', () => {
    const { container } = render(<ExecutionDeliveryNotice execution={execution()} />)
    expect(container).toBeEmptyDOMElement()
  })
})
