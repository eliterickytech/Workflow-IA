import { PoTabs, PoBreadcrumb, PoButton } from '../../components/po/Controls'
import { Navigate, useNavigate, useParams } from 'react-router-dom'
import { MANUAL_ORDER, MANUALS, isManualId } from './manuals'
import '../../styles/help.css'

export function HelpPage() {
  const { manual } = useParams()
  const navigate = useNavigate()
  if (!isManualId(manual)) return <Navigate to="/help/usuario" replace />
  const info = MANUALS[manual]
  return (
    <div className="help-page">
      <div className="page-head">
        <PoBreadcrumb className="crumb"><li>Ajuda</li><li>Manual do sistema</li><li>{info.label}</li></PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Manual do sistema</h1>
          <a className="btn-mini ghost u-ml-auto" href={info.url} target="_blank" rel="noopener noreferrer">Abrir guia em outra aba</a>
        </div>
      </div>
      <PoTabs className="help-tabs" role="tablist" aria-label="Manuais">
        {MANUAL_ORDER.map(id => (
          <PoButton key={id} type="button" role="tab" aria-selected={id === manual}
            className={`help-tab${id === manual ? ' active' : ''}`}
            onClick={() => navigate(`/help/${id}`)}>
            <i className={`fa-solid ${MANUALS[id].icon}`} aria-hidden="true" /> {MANUALS[id].label}
          </PoButton>
        ))}
      </PoTabs>
      <iframe key={manual} className="help-html-frame" title={info.label} src={info.url} />
      <p className="help-source">Fonte HTML: <code>{info.source}</code>. A busca, o índice e as imagens estão disponíveis dentro do guia.</p>
    </div>
  )
}
