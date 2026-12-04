import { useExecutionChecklist } from '../../hooks/useExecutionChecklist'
import { ExecutionChecklistList } from './ExecutionChecklistPanel'
import { StepRunTimeline, type StepRunTimelineProps } from './StepRunTimeline'

/** Uma consulta por linha do tempo; checklists pertencem aos cards dos agentes. */
export function ExecutionStageTimeline(props: StepRunTimelineProps) {
  const live = ['Running', 'Pending', 'AwaitingApproval'].includes(props.status ?? '')
  const { data, isError } = useExecutionChecklist(props.executionId, live)
  return <>
    {isError && <p role="alert">Não foi possível carregar os checklists das etapas.</p>}
    {data && !data.stages?.length && <ExecutionChecklistList checklist={data} />}
    <StepRunTimeline {...props} checklist={data} />
  </>
}
