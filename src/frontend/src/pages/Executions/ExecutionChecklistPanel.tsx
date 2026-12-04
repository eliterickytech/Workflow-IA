import { PoCheckbox } from '../../components/po/Controls'
import { useExecutionChecklist } from '../../hooks/useExecutionChecklist'
import type { ExecutionChecklistDto, ExecutionChecklistItemDto } from '../../types/api'

const SOURCE_LABEL: Record<ExecutionChecklistDto['criteriaSource'], string> = {
  Issue: 'critérios de aceite da ISSUE',
  AgentSteps: 'passos registrados pelo agente',
  Unresolved: 'ISSUE ainda não lida',
}

function by(item: ExecutionChecklistItemDto): string {
  if (item.checkedBy === 'system') return 'sistema'
  if (item.checkedBy === 'agent') return 'agente'
  return item.checkedBy ?? '—'
}

function when(iso?: string | null): string {
  return iso ? new Date(iso).toLocaleString('pt-BR') : ''
}

/** Tooltip do item: evidência, quem marcou e quando. */
function tooltip(item: ExecutionChecklistItemDto): string {
  if (!item.checked) return item.isFixed ? 'Item fixo: marcado pelo sistema ou pelo agente com evidência' : 'Pendente'
  return [`Marcado por ${by(item)} em ${when(item.checkedAt)}`, item.evidence].filter(Boolean).join('\n')
}

/**
 * Lista do checklist (somente leitura). Separada do painel para o teste renderizar sem rede.
 */
export function ExecutionChecklistList({ checklist }: { checklist: ExecutionChecklistDto }) {
  const done = checklist.items.filter((i) => i.checked).length
  return (
    <div data-testid="execution-checklist">
      <div className="ck-head">
        <i className={`fa-solid ${checklist.isComplete ? 'fa-list-check u-t-done' : 'fa-list-check'}`}></i>
        <span className="ck-head-title">Checklist obrigatório</span>
        <span className="ck-head-sub">· {SOURCE_LABEL[checklist.criteriaSource]}{checklist.criteriaSource === 'Issue' && checklist.items.some(item => item.kind === 'Step') ? ' e tarefas de desenvolvimento' : ''} · a atividade só conclui com tudo marcado</span>
        <span className="ck-progress">{done}/{checklist.items.length}</span>
      </div>
      <ul className="ck-list">
        {checklist.items.map((item) => {
          const waiting = item.kind === 'AwaitingSteps'
          return (
            <li
              key={item.id}
              className={`ck-item${item.checked ? ' done' : ''}${waiting ? ' waiting' : ''}`}
              title={tooltip(item)}
            >
              <PoCheckbox
                type="checkbox"
                checked={item.checked}
                readOnly
                disabled
                aria-label={item.title}
              />
              <div className="ck-body">
                <div className="ck-title">
                  {!waiting && <span className="ck-id">{item.id}</span>}
                  {waiting ? <i className="muted">{item.title}</i> : item.title}
                </div>
                {item.checked && (
                  <div className="ck-evidence">
                    <i className="fa-solid fa-check"></i>
                    {by(item)} · {when(item.checkedAt)}
                    {item.evidence && <> · {item.evidence}</>}
                  </div>
                )}
              </div>
              <span className={`ck-kind${item.isFixed ? ' fixed' : ''}`}>{item.isFixed ? 'fixo' : item.kind === 'Step' ? 'tarefa' : 'dinâmico'}</span>
            </li>
          )
        })}
      </ul>
    </div>
  )
}

/**
 * Checklist obrigatório da execução, exibido no topo da linha do tempo. Quem marca é o agente
 * (checklist_check) e o sistema (gate de entrega, fim do workflow); aqui é só leitura e atualiza
 * sozinho enquanto a execução está viva.
 */
export function ExecutionChecklistPanel({ executionId, live }: { executionId: string; live: boolean }) {
  const { data } = useExecutionChecklist(executionId, live)
  if (!data) return null
  return <ExecutionChecklistList checklist={data} />
}
