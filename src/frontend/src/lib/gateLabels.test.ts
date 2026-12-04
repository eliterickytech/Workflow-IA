import { describe, it, expect } from 'vitest'
import { gateNameLabel, gateDetailsLabel } from './i18n'
import { createStepSequence } from '../pages/Executions/stepSequence'

describe('rotulo de aprovacao', () => {
  it('usa a posicao do plano preservando a chave interna', () => {
    const sequence = createStepSequence([], [{ stepOrder: 4 }, { stepOrder: 5 }, { stepOrder: 6 }])
    expect(gateNameLabel('step-4', sequence.label)).toBe('Etapa 1')
    expect(gateNameLabel('step-6', sequence.label)).toBe('Etapa 3')
    expect(gateNameLabel('validacao-mongo', sequence.label)).toBe('validacao-mongo')
    expect(gateNameLabel('step-4')).toBe('Etapa 4')
    expect(gateDetailsLabel('Step 4 retornou BLOQUEADO', sequence.label)).toBe('Etapa 1 retornou BLOQUEADO')
    expect(gateDetailsLabel('{"stepOrder":4}', sequence.label)).toBe('{"stepOrder":4}')
  })
})
