// DbScriptsPage — orquestra lista <-> editor via estado local, no padrao de Agentes.
// Rota unica /db_scripts.
import { useState } from 'react'
import type { DbScriptDto } from '../../types/api'
import { DbScriptsList } from './DbScriptsList'
import { DbScriptEditor, type EditorStep } from './DbScriptEditor'

type View =
  | { mode: 'list' }
  | { mode: 'edit'; scriptId: string; step: EditorStep }
  | { mode: 'new' }

export function DbScriptsPage() {
  const [view, setView] = useState<View>({ mode: 'list' })
  const back = () => setView({ mode: 'list' })

  if (view.mode === 'edit') {
    return <DbScriptEditor scriptId={view.scriptId} initialStep={view.step} onBack={back} />
  }
  if (view.mode === 'new') {
    return (
      <DbScriptEditor
        scriptId={null}
        initialStep="def"
        onBack={back}
        onCreated={(s: DbScriptDto) => setView({ mode: 'edit', scriptId: s.id, step: 'params' })}
      />
    )
  }

  return (
    <DbScriptsList
      onEdit={(s) => setView({ mode: 'edit', scriptId: s.id, step: 'def' })}
      onRun={(s) => setView({ mode: 'edit', scriptId: s.id, step: 'run' })}
      onNew={() => setView({ mode: 'new' })}
    />
  )
}
