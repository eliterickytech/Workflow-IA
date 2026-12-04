import { PoButton } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import type { ExecutionSummaryDto } from '../../types/api'
import { Modal } from '../../components/ui/Modal'
import { StatusBadge, WorkflowBadge } from '../../components/widgets/Widgets'
import { useDashboardExecutionDetail } from '../../hooks/useDashboard'
import { fmtDateTime, fmtDuration, fmtMinutes, fmtTokens, fmtUSDp, issueLabel } from './format'
import { describeTokens } from '../../lib/tokens'
import { TokensValue } from '../../components/widgets/TokensValue'

/**
 * Drawer "Visualizar" da tabela "Atividades em andamento" (Painel Workflow): ISSUE,
 * workflow, início/fim, hooks disparados (vezes e minutos), quem executou, com a squad,
 * e o consumo (etapas, tokens e custo; "n/r" quando a CLI não informa o custo).
 *
 * Abre já com o que a linha da tabela tem (ISSUE, workflow, início, usuário) e completa
 * com o detalhe do backend (`GET /api/dashboard/executions/{id}`), que traz os hooks.
 */
export function ExecutionDetailDrawer({
  execution,
  onClose,
  onOpenExec,
}: {
  execution: ExecutionSummaryDto
  onClose: () => void
  onOpenExec: (id: string) => void
}) {
  const detail = useDashboardExecutionDetail(execution.id)
  const d = detail.data

  const issue = d?.issue ?? issueLabel(execution)
  const workflow = d?.workflowName ?? execution.workflowName ?? 'unknown'
  const startedAt = d?.startedAt ?? execution.startedAt
  const completedAt = d ? d.completedAt : execution.completedAt
  const userName = d?.userName ?? execution.ownerName
  const squad = d?.squad ?? execution.ownerSquad
  const status = d?.status ?? execution.status

  return (
    <Modal
      title="Detalhe da atividade"
      icon="fa-eye"
      width="w-620"
      onClose={onClose}
      closeOnScrim
      footer={
        <PoButton type="button" className="btn-mini brand" onClick={() => onOpenExec(execution.id)}>
          <i className="fa-solid fa-arrow-up-right-from-square"></i> Abrir execução
        </PoButton>
      }
    >
      <div>
        <div className="exec-drawer-section">Nome da Issue</div>
        <div className="exec-drawer-issue">
          {issue}
        </div>
      </div>

      <div className="modal-grid">
        <div>
          <small>Workflow</small>
          <WorkflowBadge wf={workflow} />
        </div>
        <div>
          <small>Status</small>
          <StatusBadge status={status} />
        </div>
        <div>
          <small>Iniciado em</small>
          <b>{fmtDateTime(startedAt)}</b>
        </div>
        <div>
          <small>Finalizado em</small>
          <b>{completedAt ? fmtDateTime(completedAt) : 'em andamento'}</b>
        </div>
        <div>
          <small>Usuário que executou a ISSUE</small>
          <b>{userName || '—'}</b>
        </div>
        <div>
          <small>Squad do usuário</small>
          <b>{squad || '—'}</b>
        </div>
        {d && (
          <div>
            <small>Tempo decorrido pelo agente</small>
            <b>{fmtDuration(d.agentMs)}</b>
          </div>
        )}
        {d && (
          <div>
            <small>Etapas registradas</small>
            <b>{d.stepCount ?? 0}</b>
          </div>
        )}
        {d && (
          <div>
            <small>Tokens</small>
            <b className="mono">
              <TokensValue value={describeTokens(d.totalTokens ?? 0, d.tokensEstimatedSteps ?? 0, d.tokensNotMeasuredSteps ?? 0, fmtTokens)} />
            </b>
          </div>
        )}
        {d && (
          <div>
            <small>Custo</small>
            <b className="mono" title={d.costReported ? undefined : 'Custo não reportado pela CLI'}>
              {d.costReported ? fmtUSDp(d.totalCostUsd ?? 0) : 'n/r'}
            </b>
          </div>
        )}
      </div>

      <div className="exec-drawer-section">Hooks disparados</div>
      {detail.isLoading && (
        <div className="u-empty-cell">
          <i className="fa-solid fa-circle-notch fa-spin"></i> Carregando hooks…
        </div>
      )}
      {detail.isError && <div className="u-empty-cell">Não foi possível carregar os hooks desta execução.</div>}
      {d && d.hooks.length === 0 && <div className="u-empty-cell">Nenhum hook disparado nesta execução.</div>}
      {d && d.hooks.length > 0 && (
        <div className="table-wrap">
          <PoTable className="rt-table">
            <thead>
              <tr>
                <th>Hook</th>
                <th className="ta-r">Vezes</th>
                <th className="ta-r">Minutos</th>
              </tr>
            </thead>
            <tbody>
              {d.hooks.map((h) => (
                <tr key={h.hookName}>
                  <td className="mono">{h.hookName}</td>
                  <td className="ta-r">{h.count}</td>
                  <td className="ta-r mono" title={fmtDuration(h.totalMs)}>
                    {fmtMinutes(h.totalMs)}
                  </td>
                </tr>
              ))}
            </tbody>
            <tfoot>
              <tr>
                <td className="u-fw-700">Total</td>
                <td className="ta-r u-fw-700">{d.hookTotalCount}</td>
                <td className="ta-r mono u-fw-700" title={fmtDuration(d.hookTotalMs)}>
                  {fmtMinutes(d.hookTotalMs)}
                </td>
              </tr>
            </tfoot>
          </PoTable>
        </div>
      )}
    </Modal>
  )
}
