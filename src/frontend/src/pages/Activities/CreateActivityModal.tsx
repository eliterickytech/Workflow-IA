import { PoDialog } from '../../components/po/Dialog'
import { PoButton, PoInput, PoSelect, PoTextarea } from '../../components/po/Controls'
import { useMemo, useState } from 'react'
import {
  useCreateActivity,
  useMyProjects,
  useSubProjects,
  useWorkflowOptions,
} from '../../hooks/useActivities'
import { useEstimationRule, unitLabel, unitSuffix } from '../../hooks/useEstimationRule'
import { api, apiErrorMessage } from '../../lib/api'
import type { JiraIssueDto } from '../../types/api'

interface Props {
  onClose: () => void
  onCreated: (id: string) => void
}

interface FormState {
  code: string
  title: string
  description: string
  sprint: string
  workflowId: string
  projectId: string
  /** String para o input controlado; convertida para number no submit. Vazia = sem valor. */
  estimate: string
  subProjectIds: string[]
}

const EMPTY: FormState = {
  code: '',
  title: '',
  description: '',
  sprint: '',
  workflowId: '',
  projectId: '',
  estimate: '',
  subProjectIds: [],
}

// Skeleton exibido enquanto a busca no Jira preenche os campos.
function JiraSkeleton() {
  return (
    <div className="u-col u-gap-14" aria-hidden="true">
      <div className="form-grid">
        <div className="sk-field"><span className="sk-bar sk-label"></span><span className="sk-bar sk-input"></span></div>
        <div className="sk-field"><span className="sk-bar sk-label"></span><span className="sk-bar sk-input"></span></div>
      </div>
      <div className="form-grid">
        <div className="sk-field"><span className="sk-bar sk-label"></span><span className="sk-bar sk-input"></span></div>
        <div className="sk-field"><span className="sk-bar sk-label"></span><span className="sk-bar sk-input"></span></div>
      </div>
      <div className="sk-field"><span className="sk-bar sk-label"></span><span className="sk-bar sk-text"></span></div>
      <div className="sk-field">
        <span className="sk-bar sk-label"></span>
        <div className="u-row u-wrap u-gap-6 u-mt-6">
          <span className="sk-bar sk-chip"></span>
          <span className="sk-bar sk-chip"></span>
          <span className="sk-bar sk-chip"></span>
        </div>
      </div>
    </div>
  )
}

export function CreateActivityModal({ onClose, onCreated }: Props) {
  const [form, setForm] = useState<FormState>(EMPTY)
  const [errors, setErrors] = useState<Partial<Record<keyof FormState, string>>>({})
  const [jiraLoading, setJiraLoading] = useState(false)
  const [jiraError, setJiraError] = useState<string | null>(null)
  const [jiraOk, setJiraOk] = useState<string | null>(null)
  const createActivity = useCreateActivity()
  const { data: workflows } = useWorkflowOptions()
  const { data: myProjects } = useMyProjects()
  // Filtra sub-projetos por projeto selecionado (backend usa ?projectId=).
  const { data: subProjects } = useSubProjects(form.projectId || undefined)
  // Regra ativa para saber o que "1 ponto" significa (pontos/horas/dias).
  const { data: estimationRule } = useEstimationRule()

  const set = <K extends keyof FormState>(field: K) =>
    (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>) =>
      setForm((f) => ({ ...f, [field]: e.target.value }))

  // O endpoint devolve ativos e inativos (a tela de Subprojetos precisa dos dois).
  // Atividade nova so pode nascer sobre subprojeto ativo, entao filtramos por isActive.
  const availableSubProjects = useMemo(() => {
    if (!subProjects) return []
    return subProjects.filter((s) => s.isActive).sort((a, b) => a.name.localeCompare(b.name))
  }, [subProjects])

  const toggleSubProject = (id: string) => {
    setForm((f) => ({
      ...f,
      subProjectIds: f.subProjectIds.includes(id)
        ? f.subProjectIds.filter((x) => x !== id)
        : [...f.subProjectIds, id],
    }))
  }

  // Busca a ISSUE no Jira e autopreenche titulo, sprint e contexto.
  const searchJira = async () => {
    const key = form.code.trim()
    if (!key || jiraLoading) return
    setJiraError(null)
    setJiraOk(null)
    setErrors((e) => ({ ...e, code: undefined }))
    setJiraLoading(true)
    try {
      const res = await api.get<JiraIssueDto>(`/api/jira/issue/${encodeURIComponent(key)}`)
      const d = res.data
      setForm((f) => ({
        ...f,
        code: d.key || f.code,
        title: d.summary?.trim() || f.title,
        sprint: d.sprint?.trim() || f.sprint,
        description: d.description?.trim() || f.description,
        estimate: d.storyPoints != null && d.storyPoints > 0
          ? String(d.storyPoints)
          : f.estimate,
      }))
      setJiraOk(
        `Importado do Jira${d.status ? ` · ${d.status}` : ''}` +
        (d.sprint ? ` · ${d.sprint}` : '') +
        (d.storyPoints != null ? ` · ${d.storyPoints} story point${d.storyPoints !== 1 ? 's' : ''}` : ''),
      )
    } catch (e) {
      const err = e as { response?: { data?: { message?: string } } }
      setJiraError(err.response?.data?.message ?? 'Nao foi possivel buscar a ISSUE no Jira.')
    } finally {
      setJiraLoading(false)
    }
  }

  const validate = () => {
    const e: Partial<Record<keyof FormState, string>> = {}
    if (!form.code.trim()) e.code = 'Obrigatório'
    if (!form.title.trim()) e.title = 'Obrigatório'
    if (!form.workflowId) e.workflowId = 'Selecione um workflow'
    if (!form.projectId) e.projectId = 'Selecione um projeto'
    const estNum = Number(form.estimate)
    if (!form.estimate.trim() || !Number.isFinite(estNum) || estNum <= 0) {
      e.estimate = 'Obrigatório · maior que zero'
    }
    setErrors(e)
    return Object.keys(e).length === 0
  }

  const handleSubmit = async (ev: React.FormEvent) => {
    ev.preventDefault()
    if (!validate()) return
    try {
      const result = await createActivity.mutateAsync({
        code: form.code.trim(),
        title: form.title.trim(),
        description: form.description.trim(),
        sprint: form.sprint.trim(),
        workflowId: form.workflowId,
        projectId: form.projectId,
        estimate: Number(form.estimate),
        subProjectIds: form.subProjectIds,
      })
      // O aviso de arquivos dessincronizados agora vem ANTES, no SyncPendingModal:
      // avisar depois de criar (o antigo window.alert) chegava tarde e fora do padrao.
      onCreated(result.id)
    } catch {
      // erro tratado pelo interceptor axios
    }
  }

  return (
    <div className="modal-scrim">
      <PoDialog className="modal w-600">
        <div className="modal-head">
          <div>
            <i className="fa-solid fa-plus u-mr-8 u-t-primary"></i>
            <b>Nova atividade</b>
          </div>
          <PoButton className="modal-x" onClick={onClose}><i className="fa-solid fa-xmark"></i></PoButton>
        </div>

        <form onSubmit={handleSubmit}>
          <div className="modal-body u-col u-gap-14">

            {/* ISSUE + buscar no Jira */}
            <div>
              <label className="form-label">ISSUE / Código *</label>
              <div className="u-row u-gap-6">
                <PoInput
                  className={`form-input${errors.code ? ' input-error' : ''}`}
                  style={{ flex: '1 1 auto', minWidth: 0 }}
                  placeholder="Ex.: DRHINOVORC-1234"
                  value={form.code}
                  onChange={set('code')}
                  onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); searchJira() } }}
                  disabled={jiraLoading}
                  autoFocus
                />
                <PoButton
                  type="button"
                  className="btn-mini brand u-nowrap"
                  onClick={searchJira}
                  disabled={jiraLoading || !form.code.trim()}
                  title="Buscar dados da ISSUE no Jira"
                >
                  {jiraLoading
                    ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Buscando…</>
                    : <><i className="fa-solid fa-magnifying-glass"></i> Buscar</>}
                </PoButton>
              </div>
              {errors.code && <span className="form-error">{errors.code}</span>}
              {jiraError && <span className="form-error"><i className="fa-solid fa-triangle-exclamation u-mr-6"></i>{jiraError}</span>}
              {jiraOk && !jiraError && <span className="form-hint u-t-done"><i className="fa-solid fa-circle-check u-mr-6"></i>{jiraOk}</span>}
              {!jiraError && !jiraOk && (
                <span className="form-hint">Preenche título, sprint e contexto a partir do Jira.</span>
              )}
            </div>

            {jiraLoading ? <JiraSkeleton /> : (
              <>
                {/* Título + Sprint */}
                <div className="form-grid">
                  <div>
                    <label className="form-label">Título *</label>
                    <PoInput
                      className={`form-input${errors.title ? ' input-error' : ''}`}
                      placeholder="Descrição curta da atividade"
                      value={form.title}
                      onChange={set('title')}
                    />
                    {errors.title && <span className="form-error">{errors.title}</span>}
                  </div>
                  <div>
                    <label className="form-label">Sprint</label>
                    <PoInput
                      className="form-input"
                      placeholder="Ex.: Sprint 42"
                      value={form.sprint}
                      onChange={set('sprint')}
                    />
                  </div>
                </div>

                {/* Estimativa (story point) */}
                <div className="form-grid">
                  <div>
                    <label className="form-label">
                      Estimativa *
                      {estimationRule && (
                        <span className="form-hint u-ml-6">
                          (em {unitLabel(estimationRule.unit)})
                        </span>
                      )}
                    </label>
                    <PoInput
                      type="number"
                      min={0}
                      step={0.5}
                      className={`form-input${errors.estimate ? ' input-error' : ''}`}
                      placeholder={
                        estimationRule?.unit === 'points' ? 'Ex.: 5 (Fibonacci)'
                        : estimationRule?.unit === 'hours' ? 'Ex.: 16'
                        : 'Ex.: 2'
                      }
                      value={form.estimate}
                      onChange={(e) => setForm((f) => ({ ...f, estimate: e.target.value }))}
                    />
                    {errors.estimate && <span className="form-error">{errors.estimate}</span>}
                    {!errors.estimate && estimationRule && Number(form.estimate) > 0 && (
                      <span className="form-hint">
                        {Number(form.estimate)} {unitSuffix(estimationRule.unit, Number(form.estimate))}
                        {estimationRule.unit === 'points' && estimationRule.daysPerPoint !== 0
                          ? ` · ~${(Number(form.estimate) * estimationRule.daysPerPoint).toFixed(1)} dia(s)`
                          : ''}
                      </span>
                    )}
                    {!errors.estimate && !form.estimate && (
                      <span className="form-hint">
                        Quando importar do Jira, vem do campo "Story Points".
                      </span>
                    )}
                  </div>
                  <div></div>
                </div>

                {/* Projeto + Workflow */}
                <div className="form-grid">
                  <div>
                    <label className="form-label">Projeto *</label>
                    <PoSelect
                      className={`form-input${errors.projectId ? ' input-error' : ''}`}
                      value={form.projectId}
                      onChange={set('projectId')}
                    >
                      <option value="">Selecione…</option>
                      {myProjects?.map((p) => (
                        <option key={p.projectId} value={p.projectId}>
                          {p.projectName} ({p.role})
                        </option>
                      ))}
                    </PoSelect>
                    {errors.projectId && <span className="form-error">{errors.projectId}</span>}
                  </div>
                  <div>
                    <label className="form-label">Workflow *</label>
                    <PoSelect
                      className={`form-input${errors.workflowId ? ' input-error' : ''}`}
                      value={form.workflowId}
                      onChange={set('workflowId')}
                    >
                      <option value="">Selecione…</option>
                      {workflows?.map((w) => (
                        <option key={w.id} value={w.id}>{w.name}</option>
                      ))}
                    </PoSelect>
                    {errors.workflowId && <span className="form-error">{errors.workflowId}</span>}
                  </div>
                </div>

                {/* Descrição */}
                <div>
                  <label className="form-label">Descrição / Contexto</label>
                  <PoTextarea
                    className="form-input u-resize-y"
                    rows={4}
                    placeholder="Contexto que será passado aos agentes…"
                    value={form.description}
                    onChange={set('description')}
                  />
                </div>

                {/* SubProjects (chips) */}
                <div>
                  <label className="form-label">
                    Subprojetos impactados
                    <span className="form-hint"> (opcional — o Arquiteto de Sistemas pode atualizar depois)</span>
                  </label>
                  <div className="u-row u-wrap u-gap-6 u-mt-6">
                    {availableSubProjects.length === 0 && (
                      <span className="form-hint u-italic">Nenhum subprojeto ativo neste projeto.</span>
                    )}
                    {availableSubProjects.map((sp) => {
                      const selected = form.subProjectIds.includes(sp.id)
                      return (
                        <PoButton
                          key={sp.id}
                          type="button"
                          onClick={() => toggleSubProject(sp.id)}
                          className={`chip${selected ? ' chip-on' : ''}`}
                        >
                          {selected ? <i className="fa-solid fa-check"></i> : null}
                          {sp.name}
                        </PoButton>
                      )
                    })}
                  </div>
                </div>

                {createActivity.isError && (
                  <div className="modal-warn">
                    <i className="fa-solid fa-triangle-exclamation"></i>{' '}
                    {apiErrorMessage(createActivity.error, 'Erro ao criar atividade. Verifique os campos e tente novamente.')}
                  </div>
                )}
              </>
            )}
          </div>

          <div className="modal-foot">
            <PoButton type="button" className="btn-mini ghost" onClick={onClose} disabled={createActivity.isPending}>
              Cancelar
            </PoButton>
            <PoButton type="submit" className="btn-mini brand" disabled={createActivity.isPending || jiraLoading}>
              {createActivity.isPending
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Criando…</>
                : <><i className="fa-solid fa-plus"></i> Criar atividade</>}
            </PoButton>
          </div>
        </form>
      </PoDialog>
    </div>
  )
}
