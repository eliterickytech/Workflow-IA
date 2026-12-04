import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { HelpPage } from './HelpPage'

function renderAt(path: string) {
  return render(<MemoryRouter initialEntries={[path]}><Routes><Route path="/help/:manual" element={<HelpPage />} /></Routes></MemoryRouter>)
}

describe('HelpPage HTML', () => {
  it('abre a fonte HTML e oferece acesso direto ao mesmo guia', () => {
    renderAt('/help/usuario')
    expect(screen.getByTitle('Manual do usuário')).toHaveAttribute('src', '/manuals/manual/index.html')
    expect(screen.getByRole('link', { name: 'Abrir guia em outra aba' })).toHaveAttribute('href', '/manuals/manual/index.html')
    expect(screen.getByRole('tab', { name: /Manual do usuário/ })).toHaveAttribute('aria-selected', 'true')
  })
  it('troca para o documento tecnico completo pela aba', async () => {
    renderAt('/help/usuario')
    await userEvent.setup().click(screen.getByRole('tab', { name: /Documentação técnica/ }))
    expect(screen.getByTitle('Documentação técnica')).toHaveAttribute('src', '/manuals/documentacao-tecnica/index.html')
    expect(screen.getByRole('tab', { name: /Documentação técnica/ })).toHaveAttribute('aria-selected', 'true')
  })
  it('redireciona identificador desconhecido ao guia do usuario', () => {
    renderAt('/help/inexistente')
    expect(screen.getByTitle('Manual do usuário')).toBeInTheDocument()
  })
})
