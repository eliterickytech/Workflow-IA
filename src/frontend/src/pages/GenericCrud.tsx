import { PoBreadcrumb } from '../components/po/Controls'
// Placeholder para as telas ainda nao construidas (CRUD das demais colecoes).
import { useLocation } from 'react-router-dom'
import { MENU } from '../components/layout/menu'

export function GenericCrud() {
  const location = useLocation()
  const id = location.pathname.slice(1) || 'dashboard'
  const entry = MENU.find((m) => 'id' in m && m.id === id) as { label?: string } | undefined
  const label = entry?.label ?? id

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Orchestrator</li>
          <li>{label}</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">{label}</h1>
        </div>
      </div>
      <div className="panel">
        <div className="panel-body">
          <div className="state-block">
            <i className="fa-solid fa-screwdriver-wrench"></i>
            <b>Tela em construção</b>
            <span>O CRUD de “{label}” entra em uma próxima iteração do Portal Admin.</span>
          </div>
        </div>
      </div>
    </div>
  )
}
