import { render } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { DualAxisChart } from './Charts'

function costAxisLabels(container: HTMLElement): string[] {
  return Array.from(container.querySelectorAll('text[fill="#f59c1a"]')).map((t) => t.textContent ?? '')
}

describe('DualAxisChart (grafico de atividades x custo)', () => {
  it('escala o eixo de custo pelo maior custo do periodo', () => {
    const { container } = render(<DualAxisChart counts={[1, 3, 2]} costs={[0.5, 4, 2]} days={[]} />)

    expect(costAxisLabels(container)).toEqual(['$4.00', '$3.00', '$2.00', '$1.00', '$0.00'])
  })

  it('abrevia custo acima de mil dolares', () => {
    const { container } = render(<DualAxisChart counts={[1, 1]} costs={[0, 2500]} />)

    expect(costAxisLabels(container)[0]).toBe('$2.5k')
  })

  it('desenha a linha de custo com um ponto por dia', () => {
    const { container } = render(<DualAxisChart counts={[1, 2, 3, 4]} costs={[1, 2, 3, 4]} />)

    const costPath = container.querySelector('path[stroke="#f59c1a"]')!.getAttribute('d')!
    expect(costPath.match(/[ML]/g)).toHaveLength(4)
  })

  it('rotula o eixo X com as datas', () => {
    const { container } = render(
      <DualAxisChart counts={[1, 2]} costs={[1, 2]} days={['2026-09-21T12:00:00', '2026-09-22T12:00:00']} />,
    )

    const labels = Array.from(container.querySelectorAll('text[text-anchor="middle"]')).map((t) => t.textContent)
    expect(labels).toEqual(['21/09', '22/09'])
  })

  it('sem dados nao desenha nada', () => {
    const { container } = render(<DualAxisChart counts={[]} costs={[]} />)

    expect(container.querySelector('svg')).toBeNull()
  })
})
