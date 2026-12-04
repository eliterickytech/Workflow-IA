import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useLocation, useNavigate } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { ActivityLiveRedirect } from './ActivityLiveRedirect'

function Destination() {
  const location = useLocation()
  const navigate = useNavigate()
  return <><output>{location.pathname}{location.search}{location.hash}</output><button onClick={() => navigate(-1)}>Voltar</button></>
}

describe('entrada padrao da atividade', () => {
  it('abre links antigos na tela ao vivo sem deixar o detalhe no historico de navegacao', async () => {
    const user = userEvent.setup()
    render(<MemoryRouter initialEntries={['/activities', '/activities/a1?origin=notification#stage-1']}>
      <Routes>
        <Route path="/activities" element={<div>Lista de atividades</div>} />
        <Route path="/activities/:id" element={<ActivityLiveRedirect />} />
        <Route path="/activities/:id/live" element={<Destination />} />
      </Routes>
    </MemoryRouter>)
    expect(await screen.findByText('/activities/a1/live?origin=notification#stage-1')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Voltar' }))
    expect(screen.getByText('Lista de atividades')).toBeInTheDocument()
  })
})
