import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { MongoEfficiencyContent } from './MongoEfficiencyPanel'
import type { MongoEfficiency, MongoQueryReview, MongoReview } from '../../hooks/useMongoEfficiency'

function review(overrides: Partial<MongoReview> = {}): MongoReview {
  return { id: 'review-1', executionId: 'exec-1', issue: 'RIC-282', repository: 'hr-management', createdAt: '2026-10-18T12:00:00Z', status: 'no-impact', specialistInvoked: true, revision: 'index-v1', summary: 'Sem impacto MongoDB', recommendation: 'Sem alteracoes', queries: [], ...overrides }
}
function query(overrides: Partial<MongoQueryReview> = {}): MongoQueryReview {
  return { name: 'employee-by-group', collection: 'Employee', queryShape: '{}', summary: 'Consulta por grupo sem índice', recommendation: 'Criar índice { companyGroupId: 1 }', changeStatus: 'recommended', comparison: null, isSuggestion: true, ...overrides }
}
function data(items: MongoReview[]): MongoEfficiency { return { total: items.length, analyzed: 1, measured: 0, regressions: 0, items, truncated: false } }

describe('MongoEfficiencyContent', () => {
  it('shows no impact without inventing a zero percent gain and opens details', async () => {
    const onDetail = vi.fn()
    render(<MongoEfficiencyContent data={data([review()])} onDetail={onDetail} />)
    expect(screen.getByText('Sim')).toBeInTheDocument()
    expect(screen.getByText('Não se aplica')).toBeInTheDocument()
    expect(screen.queryByText('0%')).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Visualizar RIC-282' }))
    expect(onDetail).toHaveBeenCalledWith('review-1')
  })
  it('does not treat an unattested report as analyzed', () => {
    render(<MongoEfficiencyContent data={data([review({ status: 'completed', specialistInvoked: false })])} onDetail={vi.fn()} />)
    expect(screen.getByText('Não')).toBeInTheDocument()
    expect(screen.getByText('Não medido')).toBeInTheDocument()
  })
  it('shows measured latency regressions in the chart when there is no comparable explain', () => {
    render(<MongoEfficiencyContent data={data([review({ status: 'completed', queries: [{ name: 'employee-active', collection: 'Employee', queryShape: '{}', summary: '', recommendation: '', changeStatus: 'applied', comparison: { comparable: true, reason: 'controlled-read', beforeMs: 100, afterMs: 125, gainPercent: -25, measurementKind: 'controlled-read' } }] })])} onDetail={vi.fn()} />)
    expect(screen.getByRole('img', { name: 'Redução por consulta' })).toBeInTheDocument()
    expect(screen.getByText('-25%')).toBeInTheDocument()
    expect(screen.getByText('employee-active:', { exact: false })).toHaveTextContent('employee-active: -25 ms')
    expect(screen.getByText('Barras: redução da mediana de latência em DEV (sem explain comparável).')).toBeInTheDocument()
  })
  it('prefers the reduction of examined documents and shows the stage change', () => {
    const work = { comparable: true, reason: 'explain', docsBefore: 10000, docsAfter: 20, docsReductionPercent: 99.8, keysBefore: 0, keysAfter: 20, keysReductionPercent: null, stageBefore: 'COLLSCAN', stageAfter: 'IXSCAN', indexBefore: null, indexAfter: 'ix_active', leftCollectionScan: true, proven: true }
    const comparison = { comparable: false, reason: 'ruido', beforeMs: 40, afterMs: 38, gainPercent: null, measurementKind: 'controlled-read', work, productionGain: null }
    render(<MongoEfficiencyContent data={{ ...data([review({ status: 'completed', queries: [{ name: 'employee-active', collection: 'Employee', queryShape: '{}', summary: '', recommendation: '', changeStatus: 'applied', comparison }] })]), measured: 1, workProven: 1 }} onDetail={vi.fn()} />)
    expect(screen.getByText('Ganho de trabalho comprovado').nextSibling).toHaveTextContent('1')
    expect(screen.getByText('99,8%')).toBeInTheDocument()
    expect(screen.getByText('docs 99,8%')).toBeInTheDocument()
    expect(screen.getByText('COLLSCAN')).toBeInTheDocument()
    expect(screen.getByText('IXSCAN')).toBeInTheDocument()
    expect(screen.getByText('Barras: redução de documentos examinados (explain executionStats).')).toBeInTheDocument()
  })
  it('does not chart a work comparison with different nReturned', () => {
    const work = { comparable: false, reason: 'nReturned diferente', docsBefore: 100, docsAfter: 10, docsReductionPercent: null, keysBefore: 0, keysAfter: 10, keysReductionPercent: null, stageBefore: 'COLLSCAN', stageAfter: 'IXSCAN', indexBefore: null, indexAfter: 'ix' }
    render(<MongoEfficiencyContent data={data([review({ status: 'completed', queries: [{ name: 'q', collection: 'Employee', queryShape: '{}', summary: '', recommendation: '', changeStatus: 'applied', comparison: { comparable: false, reason: 'x', beforeMs: 1, afterMs: 1, gainPercent: null, measurementKind: 'controlled-read', work } }] })])} onDetail={vi.fn()} />)
    expect(screen.getByText('Nenhuma comparação antes/depois confirmada neste período.')).toBeInTheDocument()
    expect(screen.getByText('Não medido')).toBeInTheDocument()
  })
  it('explains when no reviews are registered', () => {
    render(<MongoEfficiencyContent data={data([])} onDetail={vi.fn()} />)
    expect(screen.getByText('Nenhuma atividade Backend registrada para revisão neste período.')).toBeInTheDocument()
  })
  it('pagina a grade de revisoes de 10 em 10', async () => {
    const items = Array.from({ length: 12 }, (_, i) => review({ id: `r-${i}`, issue: `RIC-${i}` }))
    render(<MongoEfficiencyContent data={data(items)} onDetail={vi.fn()} />)
    expect(screen.getByText('Mostrando 10 de 12')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Próxima página' }))
    expect(screen.getByText('Mostrando 2 de 12')).toBeInTheDocument()
    expect(screen.getByText('RIC-11')).toBeInTheDocument()
  })

  it('mostra Sim, Não e — conforme a regra do servidor e o link só com sugestão', () => {
    const items = [
      review({ id: 'a', issue: 'RIC-1', status: 'completed', hasSuggestion: true, queries: [query()] }),
      review({ id: 'b', issue: 'RIC-2', status: 'no-impact', hasSuggestion: false }),
      review({ id: 'c', issue: 'RIC-3', status: 'pending', specialistInvoked: false, hasSuggestion: null }),
    ]
    render(<MongoEfficiencyContent data={data(items)} onDetail={vi.fn()} />)
    const row = (issue: string) => screen.getByText(issue).closest('tr') as HTMLElement
    const suggested = (issue: string) => within(row(issue)).getAllByRole('cell')[4]
    expect(suggested('RIC-1')).toHaveTextContent('Sim')
    expect(suggested('RIC-2')).toHaveTextContent('Não')
    expect(suggested('RIC-3')).toHaveTextContent('—')
    expect(screen.getByRole('button', { name: 'Ver sugestão de RIC-1' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Ver sugestão de RIC-2' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Ver sugestão de RIC-3' })).not.toBeInTheDocument()
    expect(within(row('RIC-2')).getAllByRole('cell')[5]).toHaveTextContent('—')
  })
  it('abre o painel lateral com o que está ruim, o que melhorar e por que fazer, e fecha no Esc', async () => {
    const work = { comparable: true, reason: 'explain', docsBefore: 120000, docsAfter: 300, docsReductionPercent: 99.75, keysBefore: 0, keysAfter: 300, keysReductionPercent: null, stageBefore: 'COLLSCAN', stageAfter: 'IXSCAN', indexBefore: null, indexAfter: 'ix_group' }
    const applied = query({ changeStatus: 'applied', problem: 'COLLSCAN em Employee filtrando por companyGroupId sem índice: 120 mil docs examinados para 300 retornados', rationale: 'Lê só as 300 chaves do grupo em vez da coleção inteira', comparison: { comparable: false, reason: 'ruido', beforeMs: 40, afterMs: 38, gainPercent: null, measurementKind: 'controlled-read', work } })
    const unchanged = query({ name: 'employee-by-id', changeStatus: 'unchanged', recommendation: '', isSuggestion: false })
    render(<MongoEfficiencyContent data={data([review({ status: 'completed', hasSuggestion: true, queries: [applied, unchanged] })])} onDetail={vi.fn()} />)
    await userEvent.click(screen.getByRole('button', { name: 'Ver sugestão de RIC-282' }))
    const dialog = screen.getByRole('dialog', { name: 'Sugestões MongoDB de RIC-282' })
    expect(within(dialog).getByText('O que está ruim')).toBeInTheDocument()
    expect(within(dialog).getByText('O que melhorar')).toBeInTheDocument()
    expect(within(dialog).getByText('Por que fazer')).toBeInTheDocument()
    expect(within(dialog).getByText(/120 mil docs examinados/)).toBeInTheDocument()
    expect(within(dialog).getByText('Criar índice { companyGroupId: 1 }')).toBeInTheDocument()
    expect(within(dialog).getByText('Lê só as 300 chaves do grupo em vez da coleção inteira')).toBeInTheDocument()
    expect(within(dialog).getByText('Aplicada')).toBeInTheDocument()
    expect(within(dialog).getByText('120.000 → 300')).toBeInTheDocument()
    expect(within(dialog).getByText('COLLSCAN')).toBeInTheDocument()
    expect(within(dialog).queryByText('employee-by-id')).not.toBeInTheDocument()
    expect(within(dialog).getByRole('button', { name: 'Fechar' })).toHaveFocus()
    await userEvent.keyboard('{Escape}')
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })
  it('revisão antiga sem problema e justificativa cai no fallback, sem inventar texto', async () => {
    render(<MongoEfficiencyContent data={data([review({ status: 'completed', hasSuggestion: true, queries: [query()] })])} onDetail={vi.fn()} />)
    await userEvent.click(screen.getByRole('button', { name: 'Ver sugestão de RIC-282' }))
    const dialog = screen.getByRole('dialog')
    expect(within(dialog).getByText('Consulta por grupo sem índice')).toBeInTheDocument()
    expect(within(dialog).getByText('Justificativa não registrada pelo especialista')).toBeInTheDocument()
    expect(within(dialog).getByText('Só recomendada')).toBeInTheDocument()
    await userEvent.click(within(dialog).getByRole('button', { name: 'Fechar' }))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })
  it('fecha o painel lateral no clique fora', async () => {
    render(<MongoEfficiencyContent data={data([review({ status: 'completed', hasSuggestion: true, queries: [query()] })])} onDetail={vi.fn()} />)
    await userEvent.click(screen.getByRole('button', { name: 'Ver sugestão de RIC-282' }))
    await userEvent.click(screen.getByRole('dialog').parentElement as HTMLElement)
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })
})
