import { Navigate, useLocation, useParams } from 'react-router-dom'

export function ActivityLiveRedirect() {
  const { id } = useParams<{ id: string }>()
  const { search, hash } = useLocation()
  return <Navigate to={{ pathname: `/activities/${id}/live`, search, hash }} replace />
}
