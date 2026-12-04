// AgentsPage — orquestra lista <-> editor via estado local (mesmo padrao do mock
// do Portal Admin). Rota unica /agents.
import { useState } from 'react'
import type { AgentDto } from '../../types/api'
import { AgentsList } from './AgentsList'
import { AgentEditor } from './AgentEditor'

type View =
  | { mode: 'list' }
  | { mode: 'edit'; agent: AgentDto }
  | { mode: 'new'; source: AgentDto | null }

export function AgentsPage() {
  const [view, setView] = useState<View>({ mode: 'list' })
  const back = () => setView({ mode: 'list' })

  if (view.mode === 'edit') {
    return <AgentEditor source={view.agent} mode="edit" onBack={back} />
  }
  if (view.mode === 'new') {
    // Duplicar reaproveita os dados da origem como um novo agente.
    const dup = view.source
      ? { ...view.source, name: `${view.source.name} (cópia)` }
      : null
    return <AgentEditor source={dup} mode="new" onBack={back} />
  }

  return (
    <AgentsList
      onEdit={(a) => setView({ mode: 'edit', agent: a })}
      onNew={() => setView({ mode: 'new', source: null })}
      onDuplicate={(a) => setView({ mode: 'new', source: a })}
    />
  )
}
