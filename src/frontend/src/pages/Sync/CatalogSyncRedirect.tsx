import { Navigate, useLocation } from 'react-router-dom'

/** Preserva retorno, projeto e hash dos links antigos; nao existem mais abas. */
export function CatalogSyncRedirect() {
  const { search, hash } = useLocation()
  const params = new URLSearchParams(search)
  params.delete('tab')
  return <Navigate to={`/sync${params.size ? `?${params.toString()}` : ''}${hash}`} replace />
}
