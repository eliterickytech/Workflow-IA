import { useState } from 'react'
import { fireEvent, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { PoBadge, PoButton, PoButtonGroup, PoDateRange, PoSelect } from './Controls'
import { PoTable } from './Table'
import { PoDialog } from './Dialog'

function TableFixture() {
  return (
    <PoTable>
      <thead>
        <tr>
          <th>Nome</th>
          <th>Quantidade</th>
          <th>Ações</th>
        </tr>
      </thead>
      <tbody>
        <tr>
          <td>Zulu</td>
          <td>12</td>
          <td>
            <button>Editar Zulu</button>
          </td>
        </tr>
        <tr>
          <td>Ágata</td>
          <td>2</td>
          <td>
            <button>Editar Ágata</button>
          </td>
        </tr>
        <tr>
          <td>Beta</td>
          <td>20</td>
          <td>
            <button>Editar Beta</button>
          </td>
        </tr>
      </tbody>
    </PoTable>
  )
}

describe('equivalentes PO UI', () => {
  it('ordena as linhas recebidas numericamente, sem perder as acoes', async () => {
    const user = userEvent.setup()
    render(<TableFixture />)
    await user.click(screen.getByRole('button', { name: 'Ordenar por Quantidade' }))
    expect(
      screen
        .getAllByRole('row')
        .slice(1)
        .map((row) => within(row).getAllByRole('cell')[1].textContent),
    ).toEqual(['2', '12', '20'])
    expect(screen.getByRole('columnheader', { name: /Quantidade/ })).toHaveAttribute(
      'aria-sort',
      'ascending',
    )
    await user.click(screen.getByRole('button', { name: 'Ordenar por Quantidade' }))
    expect(screen.getAllByRole('row')[1]).toHaveTextContent('Beta')
    expect(screen.getByRole('button', { name: 'Editar Zulu' })).toBeInTheDocument()
  })

  it('filtra por texto sem acento e permite gerenciar colunas sem ocultar todas', async () => {
    const user = userEvent.setup()
    render(<TableFixture />)
    await user.click(screen.getByRole('button', { name: 'Configurar tabela' }))
    await user.type(screen.getByRole('searchbox', { name: 'Filtrar linhas desta página' }), 'agata')
    expect(screen.getAllByRole('row')).toHaveLength(2)
    expect(screen.getAllByRole('row')[1]).toHaveTextContent('Ágata')
    await user.click(screen.getByRole('checkbox', { name: 'Quantidade' }))
    expect(screen.queryByRole('columnheader', { name: /Quantidade/ })).not.toBeInTheDocument()
    await user.click(screen.getByRole('checkbox', { name: 'Ações' }))
    expect(screen.getByRole('checkbox', { name: 'Nome' })).toBeDisabled()
  })

  it('preserva tabelas com cabecalhos agrupados e linhas expandidas', () => {
    render(
      <PoTable>
        <thead>
          <tr>
            <th colSpan={2}>Grupo</th>
          </tr>
          <tr>
            <th>Nome</th>
            <th>Detalhe</th>
          </tr>
        </thead>
        <tbody>
          <tr>
            <td colSpan={2}>Conteúdo expandido</td>
          </tr>
        </tbody>
      </PoTable>,
    )
    expect(screen.getByRole('columnheader', { name: 'Grupo' })).toHaveAttribute('colspan', '2')
    expect(screen.getByRole('columnheader', { name: 'Detalhe' })).toBeInTheDocument()
    expect(screen.getByText('Conteúdo expandido')).toBeInTheDocument()
  })

  it('busca opcoes e dispara o evento do seletor controlado original', async () => {
    const user = userEvent.setup()
    function Fixture() {
      const [value, setValue] = useState('a')
      return (
        <PoSelect
          value={value}
          aria-label="Projeto"
          onChange={(event) => setValue(event.target.value)}
        >
          <option value="a">Orçamento</option>
          <option value="b">Automação</option>
          <option value="c" disabled>
            Indisponível
          </option>
        </PoSelect>
      )
    }
    render(<Fixture />)
    await user.click(screen.getByRole('button', { name: 'Pesquisar opções: Projeto' }))
    await user.type(screen.getByRole('searchbox', { name: 'Pesquisar opções' }), 'automacao')
    await user.click(within(screen.getByRole('listbox')).getByRole('option', { name: 'Automação' }))
    expect(screen.getByRole('combobox', { name: 'Projeto' })).toHaveValue('b')
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument()
  })

  it('navega nas opcoes por teclado e fecha a busca com Escape', async () => {
    const user = userEvent.setup()
    render(
      <PoSelect aria-label="Situação">
        <option>Ativo</option>
        <option disabled>Inativo</option>
      </PoSelect>,
    )
    await user.click(screen.getByRole('button', { name: 'Pesquisar opções: Situação' }))
    await user.keyboard('{ArrowDown}')
    expect(within(screen.getByRole('listbox')).getByRole('option', { name: 'Ativo' })).toHaveFocus()
    await user.keyboard('{Escape}')
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument()
  })

  it('contem o foco no modal e devolve ao acionador ao fechar com Escape', async () => {
    const user = userEvent.setup()
    function Fixture() {
      const [open, setOpen] = useState(false)
      return (
        <>
          <button onClick={() => setOpen(true)}>Abrir</button>
          {open && (
            <PoDialog aria-label="Edição" onDismiss={() => setOpen(false)}>
              <button>Primeiro</button>
              <button>Último</button>
            </PoDialog>
          )}
        </>
      )
    }
    render(<Fixture />)
    await user.click(screen.getByRole('button', { name: 'Abrir' }))
    expect(screen.getByRole('button', { name: 'Primeiro' })).toHaveFocus()
    await user.tab({ shift: true })
    expect(screen.getByRole('button', { name: 'Último' })).toHaveFocus()
    await user.keyboard('{Escape}')
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Abrir' })).toHaveFocus()
  })

  it('preserva a ordem do foco no grupo e ignora botoes desabilitados', async () => {
    const user = userEvent.setup()
    render(
      <PoButtonGroup>
        <PoButton>Um</PoButton>
        <PoButton disabled>Dois</PoButton>
        <PoButton>Três</PoButton>
      </PoButtonGroup>,
    )
    screen.getByRole('button', { name: 'Um' }).focus()
    await user.keyboard('{ArrowRight}')
    expect(screen.getByRole('button', { name: 'Três' })).toHaveFocus()
  })

  it('limita contagem, informa valor completo e remove badge pelo botao', async () => {
    const remove = vi.fn()
    render(
      <PoBadge max={99} onRemove={remove}>
        {120}
      </PoBadge>,
    )
    expect(screen.getByTitle('120')).toHaveTextContent('99+')
    fireEvent.click(screen.getByRole('button', { name: 'Remover 120' }))
    expect(remove).toHaveBeenCalledOnce()
  })

  it('vincula os limites das datas e oferece limpeza do periodo', async () => {
    const user = userEvent.setup(),
      change = vi.fn()
    render(<PoDateRange from="2026-10-01" to="2026-10-31" onChange={change} />)
    expect(screen.getByLabelText('Data inicial')).toHaveAttribute('max', '2026-10-31')
    expect(screen.getByLabelText('Data final')).toHaveAttribute('min', '2026-10-01')
    await user.click(screen.getByText('Períodos'))
    await user.click(screen.getByRole('button', { name: 'Limpar período' }))
    expect(change).toHaveBeenCalledWith({ from: '', to: '' })
  })
})
