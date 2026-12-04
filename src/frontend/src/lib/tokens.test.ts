import { describe, expect, it } from 'vitest'
import { activityTokens, describeTokens, fmtTokenCount, stepTokens, totalTokens } from './tokens'

describe('fmtTokenCount', () => {
  it('compacta em k e M', () => {
    expect(fmtTokenCount(950)).toBe('950')
    expect(fmtTokenCount(12_400)).toBe('12k')
    expect(fmtTokenCount(1_250_000)).toBe('1.25M')
  })
})

describe('stepTokens', () => {
  it('nao medido nunca vira 0', () => {
    const d = stepTokens({ tokensUsed: 0, tokensNotMeasured: true, usageSource: 'cli:copilot' })
    expect(d.text).toBe('não medido')
    expect(d.title).toContain('desconhecidos')
    expect(d.title).toContain('cli:copilot')
  })

  it('estimado ganha "~" e a dica', () => {
    const d = stepTokens({ tokensUsed: 3_000, tokensEstimated: true, usageSource: 'estimativa' })
    expect(d.text).toBe('~3k')
    expect(d.title).toContain('Estimado')
  })

  it('medido mostra o breakdown na dica', () => {
    const d = stepTokens({ tokensUsed: 1_500, inputTokens: 1_000, outputTokens: 500, cacheReadTokens: 0, cacheWriteTokens: null })
    expect(d.text).toBe('2k')
    expect(d.title).toContain('Entrada: 1.000')
    expect(d.title).toContain('Saída: 500')
    expect(d.title).toContain('Cache leitura: 0')
    expect(d.title).not.toContain('Cache escrita')
  })

  it('aceita formato exato', () => {
    expect(stepTokens({ tokensUsed: 12_345 }, (v) => v.toLocaleString('pt-BR')).text).toBe('12.345')
  })
})

describe('totalTokens', () => {
  it('etapa estimada marca o total com "~"', () => {
    const d = totalTokens(5_000, [{ tokensUsed: 4_000 }, { tokensUsed: 1_000, tokensEstimated: true }])
    expect(d.text).toBe('~5k')
    expect(d.partial).toBe(false)
  })

  it('etapa nao medida marca o total como parcial', () => {
    const d = totalTokens(4_000, [{ tokensUsed: 4_000 }, { tokensUsed: 0, tokensNotMeasured: true }])
    expect(d.text).toBe('4k')
    expect(d.partial).toBe(true)
    expect(d.title).toContain('1 etapa sem consumo')
  })

  it('so etapas nao medidas = "não medido"', () => {
    expect(totalTokens(0, [{ tokensUsed: 0, tokensNotMeasured: true }]).text).toBe('não medido')
  })

  it('registro antigo sem flags segue como antes', () => {
    expect(totalTokens(0, [{ tokensUsed: 0 }])).toMatchObject({ text: '0', partial: false })
  })
})

describe('activityTokens', () => {
  it('sem execucao = "—"', () => {
    expect(activityTokens({ executionCount: 0, totalTokens: 0 }).text).toBe('—')
    expect(activityTokens({}).text).toBe('—')
  })

  it('nao medido sem tokens', () => {
    expect(activityTokens({ executionCount: 1, totalTokens: 0, tokensNotMeasuredSteps: 2 }).text).toBe('não medido')
  })

  it('parcial e estimado juntos', () => {
    const d = activityTokens({ executionCount: 2, totalTokens: 12_000, tokensNotMeasuredSteps: 2, tokensEstimatedSteps: 1 })
    expect(d.text).toBe('~12k')
    expect(d.partial).toBe(true)
    expect(d.title).toContain('2 etapas sem consumo')
    expect(d.title).toContain('1 etapa com tokens estimados')
  })

  it('describeTokens aceita outro formato', () => {
    expect(describeTokens(1_500, 0, 0, (v) => `${v}!`).text).toBe('1500!')
  })
})
