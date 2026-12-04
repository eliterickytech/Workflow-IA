import type { ExecutionChecklistItemDto, StageChecklistDto } from '../../types/api'
import type { ReactNode } from 'react'

function ChecklistMark({ checked, status }: { checked: boolean; status?: string }) {
  const failed = !checked && status === 'Failed'
  return <span className={`stage-checklist-mark ${checked ? 'met' : failed ? 'unmet' : 'pending'}`}
    role="img" aria-label={checked ? 'Atendido' : failed ? 'Não atendido' : 'Pendente'}>
    {checked ? '✓' : failed ? '✕' : <i className="fa-regular fa-clock" aria-hidden="true" />}
  </span>
}

export function StageChecklistPanel({ stage, developmentItems = [], planApproval }: {
  stage: StageChecklistDto; developmentItems?: ExecutionChecklistItemDto[]; planApproval?: ReactNode
}) {
  const done = stage.items.filter(item => item.checked).length
  const ownItems = stage.developmentItems ?? developmentItems
  const criteria = ownItems.filter(item => item.kind === 'Criterion')
  return <section className="stage-checklist" aria-label={`Checklist de ${stage.agentName}`}
    onClick={event => event.stopPropagation()}>
    <div className="ck-head">
      <b>Checklist da etapa</b>
      <span className="ck-progress" aria-label={`${done} de ${stage.items.length} itens atendidos`}>{done}/{stage.items.length}</span>
    </div>
    {stage.planPath && <div className="ck-evidence">Plano: {stage.planPath} · Repositório: {stage.repositoryName || 'Aguardando definição'}
      {!stage.planRegistered && ' · Aguardando os critérios e tarefas deste agente.'}</div>}
    <ol className="ck-list stage-checklist-list">
      {stage.items.map((item, index) => <li key={item.id} className="ck-item">
        <ChecklistMark checked={item.checked} status={item.status} />
        <div className="ck-body">
          <div className="ck-title">{index + 1}. {item.title}</div>
          <div className="ck-evidence">{item.evidence || (item.systemOnly
            ? 'Aguardando a finalização da execução pelo sistema.' : 'Aguardando avaliação do agente.')}
            {item.notApplicable && ' · Não aplicável, com justificativa.'}</div>
          {item.id === 'acceptance-plan' && criteria.length > 0 && <details>
            <summary>Critérios de aceite ({criteria.filter(i => i.checked).length}/{criteria.length}) · plan.md</summary>
            <ul className="stage-checklist-details">{criteria.map(task => <li key={task.id}>
              <ChecklistMark checked={task.checked} status={task.status} />{' '}{task.title}
              {task.inApprovedScope === false && <div className="ck-evidence">Fora do escopo aprovado pelo humano; não entra na conferência do item 3.</div>}
              {task.evidence && <div className="ck-evidence">{task.evidence}</div>}
              {ownItems.filter(item => item.kind === 'Task' && item.criterionId === task.id).length > 0 && <ul>
                {ownItems.filter(item => item.kind === 'Task' && item.criterionId === task.id).map(item => <li key={item.id}>
                  <ChecklistMark checked={item.checked} status={item.status} />{' '}{item.title}
                  {item.evidence && <div className="ck-evidence">{item.evidence}</div>}
                </li>)}
              </ul>}
            </li>)}</ul>
          </details>}
          {item.id === 'acceptance-plan' && planApproval}
          {item.id === 'diff-check' && criteria.some(c => c.inApprovedScope === false) && <div className="ck-evidence">
            Conferência limitada aos {criteria.filter(c => c.inApprovedScope !== false).length} CAs aprovados pelo humano.
          </div>}
        </div>
      </li>)}
    </ol>
  </section>
}
