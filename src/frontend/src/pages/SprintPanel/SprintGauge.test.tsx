import { render, screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { SprintGauge } from './SprintGauge'

vi.mock('react-apexcharts', () => ({ default: () => <div /> }))

describe('SprintGauge', () => {
  it.each([[36, 41.7, '41,70%'], [0, 41.7, '0,00%']])(
    'mostra o percentual sem depender do texto interno do ApexCharts (%s issues)',
    (totalCount, completedPercent, expected) => {
      render(<SprintGauge totalCount={totalCount} completedPercent={completedPercent}
        elapsedPercent={100} doneCount={totalCount ? 15 : 0} health="late" />)
      expect(screen.getByText(expected)).toHaveClass('sp-gauge-percent')
      expect(screen.getByText(expected)).toBeVisible()
    },
  )
})
