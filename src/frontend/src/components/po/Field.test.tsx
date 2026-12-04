import { createRef, useState } from 'react'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { PoCombo, PoTextareaField, PoTextField } from './Field'

describe('campos compartilhados do Portal', () => {
  it('associa label, ajuda, erro e descricao existente sem perder o ref', () => {
    const ref = createRef<HTMLInputElement>()
    const { rerender } = render(
      <PoTextField
        ref={ref}
        label="Nome"
        help="Nome do projeto"
        error="Informe o nome"
        required
        aria-describedby="externa"
      />,
    )
    const input = screen.getByRole('textbox', { name: 'Nome' })
    expect(ref.current).toBe(input)
    expect(input).toBeRequired()
    expect(input).toHaveAttribute('aria-invalid', 'true')
    expect(input.getAttribute('aria-describedby')?.split(' ')).toEqual([
      'externa',
      screen.getByText('Nome do projeto').id,
      screen.getByRole('alert').id,
    ])
    rerender(<PoTextField label="Nome" help="Nome do projeto" />)
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(screen.getByRole('textbox', { name: 'Nome' })).not.toHaveAttribute('aria-invalid')
  })

  it('gera IDs distintos e preserva readonly, disabled e campo multilinha', () => {
    render(
      <>
        <PoTextField label="Nome" defaultValue="Portal" readOnly />
        <PoTextField label="Outro nome" disabled />
        <PoTextareaField label="Descrição" rows={3} />
      </>,
    )
    expect(new Set(screen.getAllByRole('textbox').map((field) => field.id)).size).toBe(3)
    expect(screen.getByLabelText('Nome')).toHaveAttribute('readonly')
    expect(screen.getByLabelText('Outro nome')).toBeDisabled()
    expect(screen.getByLabelText('Descrição')).toHaveAttribute('rows', '3')
  })

  it('pesquisa sem acento e seleciona com teclado mantendo o valor controlado', async () => {
    function Fixture() {
      const [value, setValue] = useState('dev')
      return (
        <PoCombo label="Ambiente" value={value} onChange={(event) => setValue(event.target.value)}>
          <option value="dev">Desenvolvimento</option>
          <option value="prod">Produção</option>
        </PoCombo>
      )
    }
    const user = userEvent.setup()
    render(<Fixture />)
    await user.click(screen.getByRole('button', { name: 'Pesquisar opções: Ambiente' }))
    await user.type(screen.getByRole('searchbox'), 'producao')
    await user.keyboard('{ArrowDown}{Enter}')
    expect(screen.getByRole('combobox', { name: 'Ambiente' })).toHaveValue('prod')
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument()
    expect(screen.getByRole('combobox')).toHaveFocus()
  })

  it('desabilita a pesquisa junto do campo', () => {
    render(
      <PoCombo label="Ambiente" disabled>
        <option value="dev">Dev</option>
      </PoCombo>,
    )
    expect(screen.getByRole('combobox')).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Pesquisar opções: Ambiente' })).toBeDisabled()
  })
})
