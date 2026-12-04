import { PoBreadcrumb, PoButton, PoInput, PoSelect, PoTextarea } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoActions } from '../../components/po/Actions'
// DbScriptEditor — edicao e execucao de um script de banco, no padrao do editor de Agentes:
// cabecalho com Voltar/Salvar e stepper (Definicao, Parametros, Passos, Executar, Historico).
// Os passos usam o editor de trechos (md-editor) com a fonte legada ao lado, para converter o
// mongosh importado olhando o original. As regras (perfil, ambiente, dry-run antes do apply)
// sao do backend; aqui so se apresenta e se pede.
import { useMemo, useState } from 'react'
import { Panel, Pill } from '../../components/widgets/Widgets'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import { apiErrorMessage } from '../../lib/api'
import {
  downloadDbScriptFile,
  useCancelDbScriptRun,
  useDbScriptRuns,
  useDbScriptRunsRealtime,
  useDbScripts,
  useDbScriptTenants,
  useDbScriptVersions,
  useSaveDbScript,
  useStartDbScriptRun,
} from '../../hooks/useDbScripts'
import type {
  DbScriptDto,
  DbScriptInput,
  DbScriptParameter,
  DbScriptParameterType,
  DbScriptRunDto,
  DbScriptStep,
  DbScriptStepKind,
} from '../../types/api'
import { fmtDate, fmtNumber, MODE_LABEL, parseCanonical, placeholdersIn, scriptVisual, STATUS_LABEL } from './dbScriptDisplay'
import '../../styles/db-scripts.css'

export type EditorStep = 'def' | 'params' | 'steps' | 'run' | 'history'

const STEPS: Array<{ key: EditorStep; label: string; icon: string }> = [
  { key: 'def', label: 'Definição', icon: 'fa-sliders' },
  { key: 'params', label: 'Parâmetros', icon: 'fa-puzzle-piece' },
  { key: 'steps', label: 'Passos', icon: 'fa-code' },
  { key: 'run', label: 'Executar', icon: 'fa-play' },
  { key: 'history', label: 'Histórico', icon: 'fa-clock-rotate-left' },
]

const PARAM_TYPES: DbScriptParameterType[] = ['guid', 'guid[]', 'string', 'string[]', 'int', 'int[]', 'bool', 'date']
const STEP_KINDS: DbScriptStepKind[] = ['aggregate', 'datadogRumViews', 'deleteMany', 'updateMany', 'updateOne']
const RUM_COLUMNS = ['data_hora_brt', 'usuario', 'email', 'tenant_id', 'tela', 'url_path', 'tempo_na_tela_s', 'sessao_id']
const CAPABILITIES = [
  { key: 'read', label: 'Leitura' },
  { key: 'extraction', label: 'Extração (CSV)' },
  { key: 'write', label: 'Escrita' },
]
const ENVIRONMENTS = [{ key: 'dev', label: 'DEV' }, { key: 'prod', label: 'PROD' }]
const STATUS_COLOR: Record<string, string> = {
  queued: '#0c9abe', running: '#0c9abe', succeeded: '#2db88f', failed: '#e2484d', cancelled: '#6c757d',
}

const EMPTY: DbScriptInput = {
  key: '', name: '', description: '', category: '', isActive: false,
  capabilities: ['read', 'extraction'], environments: ['dev', 'prod'], parameters: [], steps: [],
}

function inputOf(s: DbScriptDto): DbScriptInput {
  return {
    key: s.key, name: s.name, description: s.description, category: s.category, isActive: s.isActive,
    capabilities: s.capabilities, environments: s.environments, parameters: s.parameters, steps: s.steps,
  }
}

export function DbScriptEditor({
  scriptId,
  initialStep,
  onBack,
  onCreated,
}: {
  scriptId: string | null
  initialStep: EditorStep
  onBack: () => void
  onCreated?: (s: DbScriptDto) => void
}) {
  const { data: scripts } = useDbScripts()
  const source = useMemo(() => scripts?.find((s) => s.id === scriptId) ?? null, [scripts, scriptId])
  const isNew = !scriptId

  if (!isNew && !source) {
    return <div className="empty-state"><i className="fa-solid fa-circle-notch fa-spin"></i> Carregando script…</div>
  }
  return <EditorBody key={source?.id ?? 'new'} source={source} initialStep={initialStep} onBack={onBack} onCreated={onCreated} />
}

function EditorBody({
  source,
  initialStep,
  onBack,
  onCreated,
}: {
  source: DbScriptDto | null
  initialStep: EditorStep
  onBack: () => void
  onCreated?: (s: DbScriptDto) => void
}) {
  const [form, setForm] = useState<DbScriptInput>(() => (source ? inputOf(source) : EMPTY))
  const [stepKey, setStepKey] = useState<EditorStep>(initialStep)
  const [error, setError] = useState<string | null>(null)
  const save = useSaveDbScript()
  const toast = useToast()

  const isNew = !source
  const dirty = !source || JSON.stringify(inputOf(source)) !== JSON.stringify(form)
  const heading = isNew ? 'Novo script' : source.name
  const { icon, color } = scriptVisual({ isActive: form.isActive, writes: form.steps.some((s) => ['deleteMany', 'updateMany', 'updateOne'].includes(s.kind)) })
  const stepIdx = STEPS.findIndex((s) => s.key === stepKey)

  const handleSave = async () => {
    setError(null)
    try {
      const saved = await save.mutateAsync({ id: source?.id ?? null, input: form })
      toast.success('Script salvo', `${saved.key} · v${saved.version}`)
      if (isNew) onCreated?.(saved)
    } catch (e) {
      setError(apiErrorMessage(e))
    }
  }

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li><a onClick={onBack} className="u-pointer">Scripts de Banco</a></li>
          <li>{heading}</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">
            <span className="crud-av lg" style={{ background: color }}><i className={`fa-solid ${icon}`}></i></span> {heading}
            {source && <span className="ver-chip" style={{ marginLeft: 10 }}>v{source.version}</span>}
          </h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            {!isNew && dirty && <span className="page-head-meta"><i className="fa-solid fa-circle-exclamation"></i> alterações não salvas</span>}
            <PoButton className="btn-mini ghost" onClick={onBack} disabled={save.isPending}>
              <i className="fa-solid fa-arrow-left"></i> Voltar
            </PoButton>
            <PoButton className="btn-mini brand" onClick={() => void handleSave()} disabled={save.isPending || !dirty}>
              {save.isPending
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando…</>
                : <><i className="fa-solid fa-check"></i> Salvar</>}
            </PoButton>
          </div>
        </div>
      </div>

      {error && (
        <div className="modal-warn u-pre-wrap" style={{ marginBottom: 16 }}>
          <i className="fa-solid fa-triangle-exclamation"></i> {error}
        </div>
      )}

      <div className="stepper">
        {STEPS.map((s, i) => {
          const locked = isNew && i > 0
          return (
            <PoButton
              key={s.key}
              className={`stepper-step${i === stepIdx ? ' active' : ''}${!locked && i < stepIdx ? ' done' : ''}`}
              onClick={() => setStepKey(s.key)}
              type="button"
              disabled={locked}
              title={locked ? 'Salve a definição (Passo 1) primeiro' : s.label}
            >
              <span className="stepper-n">{!locked && i < stepIdx ? <i className="fa-solid fa-check"></i> : i + 1}</span>
              <span className="stepper-label"><i className={`fa-solid ${s.icon}`}></i> {s.label}</span>
            </PoButton>
          )
        })}
      </div>

      {stepKey === 'def' && <DefinitionStep form={form} setForm={setForm} />}
      {stepKey === 'params' && <ParametersStep form={form} setForm={setForm} />}
      {stepKey === 'steps' && <StepsStep form={form} setForm={setForm} legacySource={source?.legacySource ?? null} />}
      {stepKey === 'run' && source && <RunStep script={source} dirty={dirty} />}
      {stepKey === 'history' && source && <HistoryStep script={source} />}
    </div>
  )
}

type FormProps = { form: DbScriptInput; setForm: React.Dispatch<React.SetStateAction<DbScriptInput>> }

function DefinitionStep({ form, setForm }: FormProps) {
  const toggle = (field: 'capabilities' | 'environments', value: string) =>
    setForm((f) => ({ ...f, [field]: f[field].includes(value) ? f[field].filter((v) => v !== value) : [...f[field], value] }))

  return (
    <Panel title="Definições do script">
      <div className="form-grid">
        <div className="fld">
          <label>Chave</label>
          <PoInput className="ctl mono" value={form.key} placeholder="simulation-management.lista-simulacao-gestor"
            onChange={(e) => setForm((f) => ({ ...f, key: e.target.value }))} />
        </div>
        <div className="fld">
          <label>Nome</label>
          <PoInput className="ctl" value={form.name} placeholder="Nome exibido no portal e para o agente"
            onChange={(e) => setForm((f) => ({ ...f, name: e.target.value }))} />
        </div>
        <div className="fld">
          <label>Categoria</label>
          <PoInput className="ctl" value={form.category ?? ''} placeholder="SimulationManagement"
            onChange={(e) => setForm((f) => ({ ...f, category: e.target.value }))} />
        </div>
        <div className="fld">
          <label>Ativo</label>
          <div
            className={`switch${form.isActive ? ' on' : ''}`}
            onClick={() => setForm((f) => ({ ...f, isActive: !f.isActive }))}
            title={form.isActive ? 'Clique para desativar' : 'Ative depois de converter os passos'}
            style={{ cursor: 'pointer' }}
          >
            <span className="knob"></span>
          </div>
        </div>
        <div className="fld col-2">
          <label>Descrição</label>
          <PoInput className="ctl" value={form.description ?? ''} placeholder="O que o script extrai ou corrige"
            onChange={(e) => setForm((f) => ({ ...f, description: e.target.value }))} />
        </div>
        <div className="fld">
          <label>Competências</label>
          <div className="skills-grid">
            {CAPABILITIES.map((c) => {
              const on = form.capabilities.includes(c.key)
              return (
                <label key={c.key} className={`skill-pick${on ? ' on' : ''}`} onClick={() => toggle('capabilities', c.key)}>
                  <span className="skill-check">{on && <i className="fa-solid fa-check"></i>}</span>
                  {c.label}
                </label>
              )
            })}
          </div>
        </div>
        <div className="fld">
          <label>Ambientes permitidos</label>
          <div className="skills-grid">
            {ENVIRONMENTS.map((e) => {
              const on = form.environments.includes(e.key)
              return (
                <label key={e.key} className={`skill-pick${on ? ' on' : ''}`} onClick={() => toggle('environments', e.key)}>
                  <span className="skill-check">{on && <i className="fa-solid fa-check"></i>}</span>
                  {e.label}
                </label>
              )
            })}
          </div>
        </div>
      </div>
      <div className="panel-mini-foot">
        <i className="fa-solid fa-circle-info"></i> Script com passo de escrita exige a competência <b>Escrita</b> e roda em dois tempos
        (dry-run e apply). Script de leitura ativo precisa de <b>Extração</b> para gerar o CSV.
      </div>
    </Panel>
  )
}

function ParametersStep({ form, setForm }: FormProps) {
  const used = placeholdersIn(form.steps.flatMap((s) => [s.pipeline, s.filter, s.update]))
  const setParam = (i: number, patch: Partial<DbScriptParameter>) =>
    setForm((f) => ({ ...f, parameters: f.parameters.map((p, j) => (j === i ? { ...p, ...patch } : p)) }))
  const add = () => setForm((f) => ({
    ...f, parameters: [...f.parameters, { name: '', type: 'guid', required: true, label: null, description: null }],
  }))

  return (
    <Panel
      title="Parâmetros"
      sub="· valores pedidos na execução"
      actions={<PoButton className="btn-mini ghost" onClick={add}><i className="fa-solid fa-plus"></i> Parâmetro</PoButton>}
    >
      <div className="table-wrap">
        <PoTable className="rt-table">
          <thead>
            <tr><th>Nome</th><th>Tipo</th><th>Obrigatório</th><th>Rótulo na tela</th><th>Uso</th><th className="ta-r">Ações</th></tr>
          </thead>
          <tbody>
            {form.parameters.map((p, i) => (
              <tr key={i}>
                <td><PoInput className="ctl mono" value={p.name} placeholder="BudgetCycleId" onChange={(e) => setParam(i, { name: e.target.value })} /></td>
                <td>
                  <PoSelect className="ctl" value={p.type} onChange={(e) => setParam(i, { type: e.target.value as DbScriptParameterType })}>
                    {PARAM_TYPES.map((t) => <option key={t} value={t}>{t}</option>)}
                  </PoSelect>
                </td>
                <td>
                  <div className={`switch${p.required ? ' on' : ''}`} onClick={() => setParam(i, { required: !p.required })} style={{ cursor: 'pointer' }}>
                    <span className="knob"></span>
                  </div>
                </td>
                <td><PoInput className="ctl" value={p.label ?? ''} placeholder="Ciclo orçamentário" onChange={(e) => setParam(i, { label: e.target.value || null })} /></td>
                <td>
                  <span className={`dot-status ${used.has(p.name) ? 'on' : 'off'}`}>{used.has(p.name) ? 'Usado' : 'Não usado'}</span>
                </td>
                <td className="ta-r">
                  <PoActions className="row-actions">
                    <PoButton title="Remover" className="danger"
                      onClick={() => setForm((f) => ({ ...f, parameters: f.parameters.filter((_, j) => j !== i) }))}>
                      <i className="fa-solid fa-trash"></i>
                    </PoButton>
                  </PoActions>
                </td>
              </tr>
            ))}
            {form.parameters.length === 0 && (
              <tr><td colSpan={6}><div className="empty-state"><i className="fa-solid fa-puzzle-piece"></i> Nenhum parâmetro</div></td></tr>
            )}
          </tbody>
        </PoTable>
      </div>
      <div className="panel-mini-foot">
        <i className="fa-solid fa-circle-info"></i> GUID é sempre gravado como CSUUID. Lista (<code className="mono">guid[]</code>,
        <code className="mono">int[]</code>…) aceita valores separados por vírgula. Nos passos, use{' '}
        <code className="mono">{'{"$param":"Nome"}'}</code>.
      </div>
    </Panel>
  )
}

function StepsStep({ form, setForm, legacySource }: FormProps & { legacySource: string | null }) {
  const [active, setActive] = useState(0)
  const step = form.steps[Math.min(active, form.steps.length - 1)] as DbScriptStep | undefined
  const index = Math.min(active, form.steps.length - 1)

  const used = placeholdersIn(form.steps.flatMap((s) => [s.pipeline, s.filter, s.update]))
  const declared = new Set(form.parameters.map((p) => p.name))
  const undeclared = [...used].filter((n) => !declared.has(n))

  const setStep = (patch: Partial<DbScriptStep>) =>
    setForm((f) => ({ ...f, steps: f.steps.map((s, j) => (j === index ? { ...s, ...patch } : s)) }))
  const add = () => {
    setForm((f) => ({
      ...f,
      steps: [...f.steps, {
        id: `passo${f.steps.length + 1}`, kind: 'aggregate', collection: '',
        pipeline: '[\n  { "$match": { "Active": true } }\n]', filter: null, update: null, columns: null,
      }],
    }))
    setActive(form.steps.length)
  }
  const changeKind = (kind: DbScriptStepKind) => setStep(kind === 'datadogRumViews'
    ? { kind, collection: 'rum', filter: null, update: null, columns: RUM_COLUMNS,
      pipeline: JSON.stringify({ query: '@type:view service:rh-people-budget-ui env:prod', tenantId: '', tenantName: '', from: { $param: 'From' }, to: { $param: 'To' } }, null, 2) }
    : kind === 'aggregate'
    ? { kind, filter: null, update: null, pipeline: step?.pipeline ?? '[]' }
    : { kind, pipeline: null, columns: null, filter: step?.filter ?? '{}', update: kind === 'deleteMany' ? null : step?.update ?? '{ "$set": {} }' })

  return (
    <Panel title="Passos" sub="· pipeline de leitura ou escrita tipada, com placeholders">
      {undeclared.length > 0 && (
        <div className="modal-warn u-fs-12" style={{ marginBottom: 12 }}>
          <i className="fa-solid fa-triangle-exclamation"></i> Placeholder sem parâmetro declarado: <b>{undeclared.join(', ')}</b>.
          Declare em Parâmetros.
        </div>
      )}
      <div className="md-editor">
        <div className="md-blobs">
          <div className="md-blobs-head">
            Passos <PoButton className="md-add" onClick={add} title="Adicionar passo"><i className="fa-solid fa-plus"></i></PoButton>
          </div>
          {form.steps.map((s, i) => (
            <div key={i} className={`md-blob${i === index ? ' active' : ''}`} onClick={() => setActive(i)}>
              <i className={`fa-solid ${s.kind === 'aggregate' || s.kind === 'datadogRumViews' ? 'fa-magnifying-glass' : 'fa-pen-to-square'}`}></i>
              <span>{s.id || '(sem id)'}</span>
              <span className="ver-chip" style={{ marginLeft: 'auto' }}>{s.kind}</span>
            </div>
          ))}
          {form.steps.length === 0 && <div className="empty-state" style={{ padding: 18 }}>Nenhum passo</div>}
        </div>
        {step ? (
          <div className="md-pane">
            <div className="md-col">
              <div className="md-col-head u-row u-items-center u-gap-6 ds-step-head">
                <PoInput className="ctl mono" value={step.id} title="Id do passo" placeholder="id" onChange={(e) => setStep({ id: e.target.value })} />
                <PoSelect className="ctl" value={step.kind} title="Tipo" onChange={(e) => changeKind(e.target.value as DbScriptStepKind)}>
                  {STEP_KINDS.map((k) => <option key={k} value={k}>{k === 'datadogRumViews' ? 'Datadog RUM (MCP)' : k}</option>)}
                </PoSelect>
                {step.kind !== 'datadogRumViews' && <PoInput className="ctl mono" value={step.collection} title="Coleção" placeholder="Coleção" onChange={(e) => setStep({ collection: e.target.value })} />}
                <PoButton
                  type="button"
                  className="btn-mini ghost xs u-t-failed u-ml-auto"
                  title="Excluir passo"
                  onClick={() => { setForm((f) => ({ ...f, steps: f.steps.filter((_, j) => j !== index) })); setActive(0) }}
                >
                  <i className="fa-solid fa-trash"></i>
                </PoButton>
              </div>
              {step.kind === 'aggregate' || step.kind === 'datadogRumViews' ? (
                <>
                  <div className="md-col-head">
                    <PoInput className="ctl mono" value={step.columns?.join(', ') ?? ''} placeholder="Colunas do CSV, na ordem (opcional): _id, Name, Status"
                      onChange={(e) => setStep({ columns: e.target.value.split(',').map((c) => c.trim()).filter(Boolean) })} />
                  </div>
                  <PoTextarea className="md-input mono" spellCheck={false} value={step.pipeline ?? ''} onChange={(e) => setStep({ pipeline: e.target.value })} />
                </>
              ) : (
                <>
                  <div className="md-col-head">Filtro (obrigatório, não vazio)</div>
                  <PoTextarea className="md-input mono" spellCheck={false} value={step.filter ?? ''} onChange={(e) => setStep({ filter: e.target.value })} />
                  {step.kind !== 'deleteMany' && (
                    <>
                      <div className="md-col-head">Update</div>
                      <PoTextarea className="md-input mono" spellCheck={false} value={step.update ?? ''} onChange={(e) => setStep({ update: e.target.value })} />
                    </>
                  )}
                </>
              )}
            </div>
            <div className="md-col">
              <div className="md-col-head"><i className="fa-solid fa-scroll"></i> {legacySource ? 'Fonte legada (mongosh importado)' : 'Referência'}</div>
              {step.kind === 'datadogRumViews' ? (
                <div className="md-preview u-fs-12">
                  <p>Consulta de views pelo MCP Datadog cadastrado no multiagente.</p>
                  <p>Use <code>from</code> e <code>to</code> com parâmetros do tipo <code>date</code>, incluindo o fuso horário.</p>
                  <p>Defina <code>tenantId</code> e <code>tenantName</code> para restringir a contagem e o CSV ao cliente do script.</p>
                  <p>O token pessoal é lido do cadastro em Configuração pessoal &gt; MCPs. Não é necessário informar tenant MongoDB.</p>
                </div>
              ) : legacySource ? (
                <div className="md-preview u-pre-wrap mono u-fs-12">{legacySource}</div>
              ) : (
                <div className="md-preview u-fs-12">
                  <p><code>{'{"$param":"Nome"}'}</code> recebe o valor já convertido (GUID sempre CSUUID).</p>
                  <p><code>{'{"$optional":"Nome","value":…}'}</code> some quando o parâmetro não é informado.</p>
                  <p><code>{'{"$fromStep":"passo","field":"_id"}'}</code> leva os valores de um passo de leitura anterior para o filtro da escrita.</p>
                  <p>Estágios <code>$out</code>, <code>$merge</code>, <code>$function</code> e <code>$where</code> são recusados.</p>
                </div>
              )}
            </div>
          </div>
        ) : (
          <div className="empty-state">
            <i className="fa-solid fa-code"></i>
            {legacySource ? 'Adicione um passo e converta o mongosh importado.' : 'Adicione um passo para começar.'}
            {legacySource && <div className="md-preview u-pre-wrap mono u-fs-12 ta-l" style={{ marginTop: 12 }}>{legacySource}</div>}
          </div>
        )}
      </div>
    </Panel>
  )
}

function RunStep({ script, dirty }: { script: DbScriptDto; dirty: boolean }) {
  const isDatadog = script.steps.some(s => s.kind === 'datadogRumViews')
  const rumTenant = useMemo(() => {
    try {
      const definition = JSON.parse(script.steps.find(s => s.kind === 'datadogRumViews')?.pipeline ?? '{}') as { tenantId?: unknown; tenantName?: unknown }
      return typeof definition.tenantId === 'string' && definition.tenantId.trim()
        && typeof definition.tenantName === 'string' && definition.tenantName.trim()
        ? { id: definition.tenantId, name: definition.tenantName } : null
    } catch { return null }
  }, [script.steps])
  const [environment, setEnvironment] = useState(script.environments[0] ?? 'dev')
  const [tenant, setTenant] = useState('')
  const [values, setValues] = useState<Record<string, string>>({})
  const [issue, setIssue] = useState('')
  const [outputPath, setOutputPath] = useState('')
  const tenants = useDbScriptTenants(environment, !isDatadog)
  const runs = useDbScriptRuns(script.id)
  useDbScriptRunsRealtime(script.id)
  const start = useStartDbScriptRun()
  const confirm = useConfirm()
  const toast = useToast()

  const missing = script.parameters.filter((p) => p.required && !values[p.name]?.trim()).map((p) => p.name)
  const needsPath = !issue.trim() && !outputPath.trim()
  const canRun = script.isActive && !dirty && (isDatadog ? !!rumTenant : !!tenant) && missing.length === 0 && !needsPath && !start.isPending

  const submit = async (mode: 'extract' | 'dryRun' | 'apply', dryRun?: DbScriptRunDto) => {
    const target = dryRun ? { environment: dryRun.environment, tenant: dryRun.tenantDatabase } : { environment, tenant }
    if (target.environment === 'prod' || mode === 'apply') {
      const ok = await confirm({
        title: mode === 'apply' ? 'Aplicar escrita?' : 'Executar em PROD?',
        message: mode === 'apply'
          ? <>Vai <b>gravar</b> no banco de {target.environment.toUpperCase()} ({dryRun?.tenant}) o que o dry-run mostrou:{' '}
            {dryRun?.writeResults.map((w) => `${w.stepId}: ${fmtNumber(w.matched)}`).join(', ')}.</>
          : isDatadog ? <>Gerar o CSV de <b>{script.name}</b> para o tenant <b>{rumTenant?.name}</b> usando sua conexão MCP Datadog em produção?</>
            : <>Executar <b>{script.name}</b> no banco de produção ({tenant})?</>,
        confirmLabel: mode === 'apply' ? 'Aplicar' : 'Executar',
        cancelLabel: 'Cancelar',
        tone: mode === 'apply' ? 'danger' : 'warn',
      })
      if (!ok) return
    }
    try {
      await start.mutateAsync({
        script: script.key,
        ...target,
        parameters: dryRun ? parseCanonical(dryRun.parameters) : Object.fromEntries(Object.entries(values).filter(([, v]) => v.trim())),
        mode,
        dryRunId: dryRun?.id ?? null,
        issue: (dryRun?.issue ?? issue.trim()) || null,
        outputPath: dryRun ? null : outputPath.trim() || null,
      })
      toast.success('Execução na fila', 'Acompanhe o progresso em Execuções.')
    } catch (e) {
      toast.error('Execução recusada', apiErrorMessage(e))
    }
  }

  if (!script.isActive) {
    return (
      <Panel title="Executar">
        <div className="modal-warn u-fs-12">
          <i className="fa-solid fa-circle-info"></i> Script aguardando conversão: preencha os Passos, ative em Definição e salve para executar.
        </div>
      </Panel>
    )
  }

  return (
    <div className="u-col u-gap-14">
      <Panel
        title="Executar"
        sub={script.writes ? '· escrita: dry-run e depois apply' : '· extração em CSV'}
        actions={
          <PoButton className="btn-mini brand" disabled={!canRun} onClick={() => void submit(script.writes ? 'dryRun' : 'extract')}>
            <i className={`fa-solid ${script.writes ? 'fa-vial' : 'fa-file-csv'}`}></i> {script.writes ? 'Rodar dry-run' : 'Extrair CSV'}
          </PoButton>
        }
      >
        {dirty && (
          <div className="modal-warn u-fs-12" style={{ marginBottom: 12 }}>
            <i className="fa-solid fa-circle-exclamation"></i> Há alterações não salvas: salve antes de executar.
          </div>
        )}
        <div className="form-grid">
          <div className="fld">
            <label>Ambiente</label>
            <PoSelect className="ctl" value={environment} onChange={(e) => { setEnvironment(e.target.value); setTenant('') }}>
              {script.environments.map((e) => <option key={e} value={e}>{e.toUpperCase()}</option>)}
            </PoSelect>
          </div>
          {isDatadog ? <div className="fld">
            <label>Fonte</label>
            <div>MCP Datadog · {rumTenant ? `Tenant ${rumTenant.name}` : 'Tenant não configurado'}</div>
          </div> : <div className="fld">
            <label>Tenant (cliente)</label>
            <PoSelect className="ctl" value={tenant} onChange={(e) => setTenant(e.target.value)} disabled={tenants.isLoading}>
              <option value="">{tenants.isLoading ? 'Carregando…' : tenants.isError ? 'Ambiente sem conexão cadastrada' : 'Selecione…'}</option>
              {(tenants.data ?? []).map((t) => <option key={t.database} value={t.database}>{t.client}{t.smallName ? ` (${t.smallName})` : ''}</option>)}
            </PoSelect>
          </div>}
          {script.parameters.map((p) => (
            <div key={p.name} className="fld">
              <label>{p.label || p.name}{p.required ? '' : ' (opcional)'} <span className="muted">· {p.type}</span></label>
              <PoInput
                className={`ctl${p.type.startsWith('guid') ? ' mono' : ''}`}
                value={values[p.name] ?? ''}
                placeholder={p.type.startsWith('guid') ? 'C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898' : p.type === 'date' ? '2026-11-01T00:00:00-03:00' : p.type.endsWith('[]') ? 'valor1, valor2' : ''}
                onChange={(e) => setValues((v) => ({ ...v, [p.name]: e.target.value }))}
              />
            </div>
          ))}
          <div className="fld">
            <label>ISSUE (opcional)</label>
            <PoInput className="ctl" value={issue} placeholder="RIC-123" onChange={(e) => setIssue(e.target.value)} />
          </div>
          <div className="fld">
            <label>Pasta de saída{issue.trim() ? ' (opcional)' : ''}</label>
            <PoInput
              className="ctl mono"
              value={outputPath}
              placeholder={issue.trim() ? 'data/{slug}/out/{ISSUE}/extracoes' : 'C:\\Extracoes'}
              onChange={(e) => setOutputPath(e.target.value)}
            />
          </div>
        </div>
        <div className="panel-mini-foot">
          <i className="fa-solid fa-circle-info"></i>
          {missing.length > 0 && <> Falta: <b>{missing.join(', ')}</b>.</>}
          {needsPath && <> Sem ISSUE, informe a pasta de saída.</>}
          {script.writes
            ? <> O dry-run gera o backup (CSV) e conta o que seria afetado, sem gravar; o <b>Aplicar</b> aparece na execução e só vale com os mesmos dados, na mesma versão, por até 60 minutos.</>
            : isDatadog ? <> O CSV é gerado pelo MCP Datadog com o token pessoal cadastrado no Portal. {rumTenant ? <>Somente acessos vinculados ao tenant {rumTenant.name} são incluídos.</> : <>Configure o tenant no cadastro do script.</>}</>
              : <> O arquivo é gerado em background: <code className="mono">{'{script}-{ambiente}-{tenant}-{data}.csv'}</code>.</>}
        </div>
      </Panel>

      <Panel title="Execuções" sub={`· ${runs.data?.length ?? 0}`}>
        {runs.isLoading && <div className="empty-state"><i className="fa-solid fa-circle-notch fa-spin"></i> Carregando…</div>}
        {runs.data?.length === 0 && <div className="empty-state"><i className="fa-solid fa-clock-rotate-left"></i> Nenhuma execução ainda.</div>}
        {(runs.data ?? []).map((r) => (
          <RunCard
            key={r.id}
            run={r}
            applied={(runs.data ?? []).some((o) => o.dryRunId === r.id && o.status !== 'failed' && o.status !== 'cancelled')}
            onApply={() => void submit('apply', r)}
          />
        ))}
      </Panel>
    </div>
  )
}

function RunCard({ run, applied, onApply }: { run: DbScriptRunDto; applied: boolean; onApply: () => void }) {
  const cancel = useCancelDbScriptRun()
  const toast = useToast()
  const active = run.status === 'queued' || run.status === 'running'
  const canApply = run.mode === 'dryRun' && run.status === 'succeeded' && !applied

  return (
    <div className="ds-run">
      <div className="ds-run-head">
        <Pill color={STATUS_COLOR[run.status]}>{STATUS_LABEL[run.status] ?? run.status}</Pill>
        <b>{MODE_LABEL[run.mode] ?? run.mode}</b>
        <span className="ver-chip">{run.environment.toUpperCase()}</span>
        <span>{run.tenant}</span>
        <span className="muted">{run.origin === 'activity-artifact'
          ? `Importado da atividade ${run.issue ?? ''} · ${fmtDate(run.createdAt)}`
          : `v${run.scriptVersion} · ${fmtDate(run.createdAt)} · ${run.origin}`}</span>
        <PoActions className="row-actions u-ml-auto">
          {active && (
            <PoButton title="Cancelar" className="danger" onClick={() => cancel.mutate(run.id)} disabled={cancel.isPending}>
              <i className="fa-solid fa-stop"></i>
            </PoButton>
          )}
        </PoActions>
        {canApply && <PoButton className="btn-mini brand" onClick={onApply}><i className="fa-solid fa-bolt"></i> Aplicar</PoButton>}
      </div>
      <div className="prog-item ds-progress">
        <div className="prog-top">
          <span className="prog-label">{run.progress.stepId ?? (active ? 'preparando' : 'progresso')}</span>
          <span className="prog-val">{run.progress.percent}% · {fmtNumber(run.progress.processed)} de {fmtNumber(run.progress.total)} linhas</span>
        </div>
        <div className="prog-track" role="progressbar" aria-valuenow={run.progress.percent} aria-valuemin={0} aria-valuemax={100}>
          <span style={{ width: `${run.progress.percent}%` }} />
        </div>
      </div>
      {Object.keys(run.parameters).length > 0 && (
        <div className="muted u-fs-11 mono">{Object.entries(run.parameters).map(([k, v]) => `${k}=${v}`).join(' · ')}</div>
      )}
      {run.readWindow && (
        <div className="muted u-fs-11">
          Período consultado (Brasília): {new Date(run.readWindow.from).toLocaleString('pt-BR', { timeZone: 'America/Sao_Paulo' })}
          {' até '}{new Date(run.readWindow.to).toLocaleString('pt-BR', { timeZone: 'America/Sao_Paulo' })}.
          {' '}O limite é fixado ao solicitar a extração; acessos posteriores ficam para a próxima consulta.
        </div>
      )}
      {run.writeResults.length > 0 && (
        <div className="u-fs-12 u-mt-8">
          {run.writeResults.map((w) => (
            <div key={w.stepId}>
              <b>{w.stepId}</b> <span className="muted">({w.kind})</span>: {w.simulated
                ? <>atingiria <b>{fmtNumber(w.matched)}</b> documento(s)</>
                : <>{fmtNumber(w.deleted)} excluído(s), {fmtNumber(w.modified)} alterado(s) de {fmtNumber(w.matched)}</>}
            </div>
          ))}
        </div>
      )}
      {run.files.length > 0 && (
        <div className="ds-run-files">
          {run.files.map((f, i) => (
            <div key={f.path} className="u-row u-items-center u-gap-6">
              <i className={`fa-solid ${f.role === 'backup' ? 'fa-box-archive' : 'fa-file-csv'}`}></i>
              <code className="mono">{f.path}</code>
              <span className="muted">· {fmtNumber(f.rows)} linha(s)</span>
              <PoActions className="row-actions">
                <PoButton title="Baixar" onClick={() => downloadDbScriptFile(run, i).catch((e) => toast.error('Falha no download', apiErrorMessage(e)))}>
                  <i className="fa-solid fa-download"></i>
                </PoButton>
              </PoActions>
            </div>
          ))}
        </div>
      )}
      {run.error && (
        <div className="modal-warn u-fs-12 u-mt-8"><i className="fa-solid fa-triangle-exclamation"></i> {run.error}</div>
      )}
    </div>
  )
}

function HistoryStep({ script }: { script: DbScriptDto }) {
  const { data, isLoading } = useDbScriptVersions(script.id)
  return (
    <Panel title="Histórico de versões" sub={`· ${data?.length ?? 0}`}>
      <div className="table-wrap">
        <PoTable className="rt-table">
          <thead><tr><th>Versão</th><th>Quando</th><th>Situação</th><th>Passos</th><th>Parâmetros</th></tr></thead>
          <tbody>
            {(data ?? []).map((v) => (
              <tr key={v.id}>
                <td><span className="ver-chip">v{v.version}</span></td>
                <td>{fmtDate(v.changedAt)}</td>
                <td><span className={`dot-status ${v.snapshot.isActive ? 'on' : 'off'}`}>{v.snapshot.isActive ? 'Ativo' : 'Inativo'}</span></td>
                <td className="mono">{v.snapshot.steps.map((s) => s.id).join(', ') || '—'}</td>
                <td className="mono">{v.snapshot.parameters.map((p) => p.name).join(', ') || '—'}</td>
              </tr>
            ))}
            {!isLoading && !data?.length && (
              <tr><td colSpan={5}><div className="empty-state"><i className="fa-solid fa-clock-rotate-left"></i> Sem versões</div></td></tr>
            )}
          </tbody>
        </PoTable>
      </div>
    </Panel>
  )
}
