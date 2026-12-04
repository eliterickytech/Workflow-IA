import { describe, expect, it } from 'vitest'
import { aggregateCostLabel, aggregateCostTitle } from './cost'

describe('aggregateCostLabel', () => {
  it('custo reportado sai sem marcador', () => {
    expect(aggregateCostLabel(1.5, true)).toBe('$1.5000')
    expect(aggregateCostTitle(true)).toBeUndefined()
  })

  it('custo parcial vira piso com "+"', () => {
    expect(aggregateCostLabel(0.25, false)).toBe('$0.2500+')
    expect(aggregateCostTitle(false)).toContain('parcial')
  })
})
