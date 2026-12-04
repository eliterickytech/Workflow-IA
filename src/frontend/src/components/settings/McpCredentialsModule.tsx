import { PoInput, PoButton, PoCheckbox } from '../po/Controls'
// Configuracao pessoal > MCPs: o lugar unico das credenciais. Uma linha por integracao (Jira,
// Linear, Azure DevOps, GitHub, Bitbucket, GitLab), que alimenta as tools do orquestrador e os
// MCPs ligados a ela, e uma linha por MCP ativo que pede token proprio (Figma, Postman...).
// Tudo vai cifrado para o banco e e de la que o MCP le, sempre. O token nunca volta em claro.
import { useState } from 'react'
import { useConfirm, useToast } from '../feedback/Feedback'
import {
  useMyMcpCredentials,
  useMySettings,
  useTestConnection,
  useTestMcpCredential,
  useUpdateMySettings,
} from '../../hooks/useUserSettings'
import type {
  McpCredentialDto,
  McpCredentialStatus,
  TestConnectionResult,
  UpdateUserSettingsRequest,
  UserSettingsDto,
} from '../../types/api'

type Role = 'tracker' | 'repository'

interface FieldDef { label: string; ph?: string; required?: boolean }

interface IntegrationCfg {
  /** Chave canonica da integracao (a mesma do fallback declarado no MCP). */
  key: string
  name: string
  icon: string
  color: string
  /** Provider gravado em tracker/repository. */
  provider: string
  roles: Role[]
  host?: FieldDef
  organization?: FieldDef
  /** Projeto do Boards: so vale no papel de rastreador. */
  project?: FieldDef
  userLabel: string
  userPh?: string
  patLabel: string
  hint: string
  helpUrl?: string
  /** Tools do proprio orquestrador que usam esta credencial. */
  nativeTools?: string
}

const INTEGRATIONS: IntegrationCfg[] = [
  {
    key: 'jira', name: 'Jira', icon: 'fa-brands fa-jira', color: '#2684FF', provider: 'jira', roles: ['tracker'],
    host: { label: 'URL da instância', ph: 'https://jiraproducao.totvs.com.br', required: true },
    project: { label: 'Projeto (opcional)', ph: 'DRHCALCORC' },
    userLabel: 'E-mail do usuário', userPh: 'nome@totvs.com.br', patLabel: 'PAT / API token',
    hint: 'Cloud (*.atlassian.net): API token do id.atlassian.com. Server/Data Center: Personal Access Token gerado no próprio Jira.',
    nativeTools: 'tools jira_* do MCP orchestrator',
  },
  {
    key: 'linear', name: 'Linear', icon: 'fa-solid fa-bars-staggered', color: '#5E6AD2', provider: 'linear', roles: ['tracker'],
    userLabel: 'Usuário', patLabel: 'API key',
    hint: 'API key pessoal do Linear (Settings → Security & access → API).',
    helpUrl: 'https://linear.app/settings/account/security',
  },
  {
    key: 'azure-devops', name: 'Azure DevOps', icon: 'fa-brands fa-microsoft', color: '#0078D7', provider: 'azuredevops',
    roles: ['tracker', 'repository'],
    organization: { label: 'Organização', ph: 'totvstfs', required: true },
    project: { label: 'Projeto do Boards', ph: 'HR-PeopleBudget' },
    userLabel: 'Usuário', userPh: 'nome@totvs.com.br', patLabel: 'PAT',
    hint: 'Um PAT só para Boards e Repos: escopos Work Items (Read) e Code (Read & Write).',
    helpUrl: 'https://dev.azure.com/totvstfs/_usersSettings/tokens',
  },
  {
    key: 'github', name: 'GitHub', icon: 'fa-brands fa-github', color: '#9aa4b2', provider: 'github', roles: ['repository'],
    organization: { label: 'Organização (opcional)', ph: 'totvs' },
    userLabel: 'Usuário', patLabel: 'PAT',
    hint: 'PAT clássico ou fine-grained com acesso aos repositórios.',
    helpUrl: 'https://github.com/settings/tokens',
  },
  {
    key: 'bitbucket', name: 'Bitbucket', icon: 'fa-brands fa-bitbucket', color: '#2684FF', provider: 'bitbucket', roles: ['repository'],
    organization: { label: 'Workspace', ph: 'seu-workspace' },
    userLabel: 'Usuário', patLabel: 'App password',
    hint: 'App password do Bitbucket com acesso a repositórios.',
    helpUrl: 'https://bitbucket.org/account/settings/app-passwords/',
  },
  {
    key: 'gitlab', name: 'GitLab', icon: 'fa-brands fa-gitlab', color: '#FC6D26', provider: 'gitlab', roles: ['repository'],
    host: { label: 'URL da instância (vazio = gitlab.com)', ph: 'https://gitlab.com' },
    organization: { label: 'Grupo (opcional)', ph: 'totvs' },
    userLabel: 'Usuário', patLabel: 'Personal access token',
    hint: 'Personal access token com escopos read_api e read_repository (write_repository para abrir MR).',
    helpUrl: 'https://gitlab.com/-/user_settings/personal_access_tokens',
  },
]

const INTEGRATION_KEYS = new Set(INTEGRATIONS.map((i) => i.key))

const ROLE_LABEL: Record<Role, string> = { tracker: 'Rastreador', repository: 'Repositório' }

const STATUS: Record<McpCredentialStatus, { label: string; tone: string }> = {
  configured: { label: 'Conectado', tone: 'ok' },
  expiring: { label: 'Vence em breve', tone: 'warn' },
  expired: { label: 'Vencido', tone: 'err' },
  fallback: { label: 'Usando integração', tone: 'info' },
  missing: { label: 'Ausente', tone: 'muted' },
}

function day(iso?: string | null): string {
  if (!iso) return ''
  const d = new Date(iso)
  return isNaN(+d) ? '' : d.toLocaleDateString('pt-BR', { timeZone: 'UTC' })
}

function errMessage(e: unknown): string {
  const data = (e as { response?: { data?: { message?: string; detail?: string } } })?.response?.data
  return data?.message ?? data?.detail ?? (e instanceof Error ? e.message : 'Erro inesperado.')
}

function TokenField({
  label, value, placeholder, onChange,
}: { label: string; value: string; placeholder: string; onChange: (v: string) => void }) {
  const [show, setShow] = useState(false)
  return (
    <div className="cfg-field" style={{ flex: '1 1 260px' }}>
      <label className="form-label">{label}</label>
      <div className="cfg-pat">
        <i className="fa-solid fa-key"></i>
        <PoInput
          type={show ? 'text' : 'password'}
          autoComplete="new-password"
          value={value}
          placeholder={placeholder}
          onChange={(e) => onChange(e.target.value)}
        />
        <PoButton type="button" onClick={() => setShow((v) => !v)} title={show ? 'Ocultar' : 'Mostrar'}>
          <i className={`fa-solid ${show ? 'fa-eye-slash' : 'fa-eye'}`}></i>
        </PoButton>
      </div>
    </div>
  )
}

function TextField({
  def, value, onChange, mono,
}: { def: FieldDef; value: string; onChange: (v: string) => void; mono?: boolean }) {
  return (
    <div className="cfg-field" style={{ flex: '1 1 220px' }}>
      <label className="form-label">{def.label}{def.required ? ' *' : ''}</label>
      <PoInput className={`form-input${mono ? ' mono' : ''}`} value={value} placeholder={def.ph} onChange={(e) => onChange(e.target.value)} />
    </div>
  )
}

function TestResult({ result }: { result: TestConnectionResult | null }) {
  if (!result) return null
  return (
    <div className="pset-desc" style={{ color: result.ok ? 'var(--st-done)' : 'var(--st-failed)' }}>
      <i className={`fa-solid ${result.ok ? 'fa-circle-check' : 'fa-circle-xmark'}`}></i> {result.message}
    </div>
  )
}

// ── Integracao (rastreador / repositorio) ──────────────────────────────────

function IntegrationRow({
  cfg, settings, mcps, projectId,
}: { cfg: IntegrationCfg; settings?: UserSettingsDto; mcps: McpCredentialDto[]; projectId?: string }) {
  const toast = useToast()
  const confirm = useConfirm()
  const update = useUpdateMySettings(projectId)
  const testConn = useTestConnection(projectId)

  const tracker = settings?.tracker?.provider === cfg.provider ? settings.tracker : null
  const repository = settings?.repository?.provider === cfg.provider ? settings.repository : null
  const activeRoles = cfg.roles.filter((r) => (r === 'tracker' ? tracker : repository))
  const configured = !!tracker?.patConfigured || !!repository?.patConfigured
  const last4 = tracker?.patLast4 ?? repository?.patLast4 ?? null
  const source = tracker ?? repository

  const [open, setOpen] = useState(false)
  const [roles, setRoles] = useState<Role[]>(activeRoles.length > 0 ? activeRoles : cfg.roles)
  const [host, setHost] = useState(source?.host ?? '')
  const [org, setOrg] = useState(source?.organization ?? '')
  const [project, setProject] = useState(settings?.tracker?.provider === cfg.provider ? settings.tracker?.project ?? '' : '')
  const [user, setUser] = useState(source?.user ?? '')
  const [pat, setPat] = useState('')
  const [result, setResult] = useState<TestConnectionResult | null>(null)
  const [testing, setTesting] = useState(false)

  const usedBy = [
    ...(cfg.nativeTools ? [cfg.nativeTools] : []),
    ...mcps.filter((m) => m.fallbackIntegration === cfg.key).map((m) => `MCP ${m.name}`),
  ]

  const toggleRole = (role: Role) =>
    setRoles((rs) => (rs.includes(role) ? rs.filter((r) => r !== role) : [...rs, role]))

  const payloadFor = (role: Role, typedPat: string | null): UpdateUserSettingsRequest => role === 'tracker'
    ? {
        tracker: {
          provider: cfg.provider, user: user.trim(),
          host: cfg.host ? (host.trim() || null) : null,
          organization: cfg.organization ? (org.trim() || null) : null,
          project: cfg.project ? (project.trim() || null) : null,
          pat: typedPat,
        },
      }
    : {
        repository: {
          provider: cfg.provider, user: user.trim(),
          host: cfg.host ? (host.trim() || null) : null,
          organization: cfg.organization ? (org.trim() || null) : null,
          pat: typedPat,
        },
      }

  const save = async () => {
    const typed = pat.trim() || null
    if (roles.length === 0) { toast.error('Escolha o uso', `Marque se o ${cfg.name} é o seu rastreador, o seu repositório ou os dois.`); return }
    if (!user.trim()) { toast.error('Informe o usuário', `O ${cfg.name} precisa do usuário.`); return }
    if (cfg.host?.required && !host.trim()) { toast.error('Informe a URL', `O ${cfg.name} precisa da URL da instância.`); return }
    if (cfg.organization?.required && !org.trim()) { toast.error('Informe a organização', `O ${cfg.name} precisa da organização.`); return }
    if (!typed && !configured) { toast.error(`Informe o ${cfg.patLabel}`, `Cole o ${cfg.patLabel} do ${cfg.name}.`); return }

    const replaced = roles
      .map((r) => (r === 'tracker' ? settings?.tracker : settings?.repository))
      .filter((c): c is NonNullable<typeof c> => !!c && c.provider !== cfg.provider && c.patConfigured)
    if (replaced.length > 0) {
      const ok = await confirm({
        title: `Usar o ${cfg.name}`,
        message: `Isto substitui o que você usa hoje (${replaced.map((c) => nameOf(c.provider)).join(' e ')}). Só um rastreador e um repositório valem por projeto.`,
        confirmLabel: 'Substituir',
        tone: 'warn',
        icon: 'fa-right-left',
      })
      if (!ok) return
    }

    try {
      await update.mutateAsync(Object.assign({}, ...roles.map((r) => payloadFor(r, typed))))
      setPat('')
      setOpen(false)
      toast.success('Credencial salva', `${cfg.name} configurado como ${roles.map((r) => ROLE_LABEL[r].toLowerCase()).join(' e ')}.`)
    } catch (e) {
      toast.error('Falha ao salvar', errMessage(e))
    }
  }

  const runTest = async () => {
    setResult(null)
    setTesting(true)
    const testRoles = (open ? roles : activeRoles).length > 0 ? (open ? roles : activeRoles) : cfg.roles
    try {
      const results: TestConnectionResult[] = []
      for (const role of testRoles) {
        const p = payloadFor(role, pat.trim() || null)
        const body = role === 'tracker' ? p.tracker! : p.repository!
        results.push(await testConn.mutateAsync({ kind: role, ...body, user: body.user || (source?.user ?? '') }))
      }
      const failed = results.find((r) => !r.ok)
      setResult(failed ?? results[0] ?? null)
    } catch (e) {
      setResult({ ok: false, message: errMessage(e) })
    } finally {
      setTesting(false)
    }
  }

  return (
    <div className="pset-row" style={{ flexWrap: 'wrap' }}>
      <div className="pset-main">
        <div className="pset-label" style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
          <i className={cfg.icon} style={{ color: cfg.color }}></i> {cfg.name}
          <span className={`pset-chip ${configured ? 'ok' : 'muted'}`}>{configured ? 'Conectado' : 'Ausente'}</span>
          {activeRoles.map((r) => <span key={r} className="pset-chip info">{ROLE_LABEL[r]}</span>)}
        </div>
        <div className="pset-desc">
          {configured
            ? [source?.user, source?.organization, source?.host, `•••• ${last4 ?? ''}`].filter(Boolean).join(' · ')
            : `Nenhuma credencial cadastrada.`}
        </div>
        {usedBy.length > 0 && <div className="pset-desc">Usada por: {usedBy.join(', ')}</div>}
        <TestResult result={result} />
      </div>
      <div className="pset-right">
        <PoButton type="button" className="btn-mini ghost" disabled={testing || (!configured && !pat.trim())} onClick={() => void runTest()}>
          <i className={`fa-solid ${testing ? 'fa-spinner fa-spin' : 'fa-plug'}`}></i> Testar
        </PoButton>
        <PoButton type="button" className="btn-mini brand" onClick={() => setOpen((v) => !v)}>
          <i className="fa-solid fa-key"></i> {configured ? 'Atualizar' : 'Cadastrar'}
        </PoButton>
      </div>
      {open && (
        <div style={{ flexBasis: '100%', marginTop: 10 }}>
          {cfg.roles.length > 1 && (
            <div style={{ display: 'flex', gap: 16, marginBottom: 10 }}>
              {cfg.roles.map((r) => (
                <label key={r} className="form-label" style={{ display: 'flex', alignItems: 'center', gap: 6, textTransform: 'none' }}>
                  <PoCheckbox type="checkbox" checked={roles.includes(r)} onChange={() => toggleRole(r)} />
                  Usar como {ROLE_LABEL[r].toLowerCase()}{r === 'tracker' ? ' (Boards)' : ' (Repos)'}
                </label>
              ))}
            </div>
          )}
          <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap', alignItems: 'flex-end' }}>
            {cfg.host && <TextField def={cfg.host} value={host} onChange={setHost} mono />}
            {cfg.organization && <TextField def={cfg.organization} value={org} onChange={setOrg} />}
            {cfg.project && roles.includes('tracker') && <TextField def={cfg.project} value={project} onChange={setProject} />}
            <TextField def={{ label: cfg.userLabel, ph: cfg.userPh, required: true }} value={user} onChange={setUser} />
            <TokenField
              label={cfg.patLabel}
              value={pat}
              placeholder={configured ? `•••• ${last4 ?? ''}: deixe em branco para manter` : `Cole o ${cfg.patLabel}`}
              onChange={setPat}
            />
          </div>
          <div className="form-hint" style={{ marginTop: 8 }}>
            <i className="fa-solid fa-circle-info"></i> {cfg.hint}
          </div>
          <div style={{ display: 'flex', gap: 8, marginTop: 10 }}>
            <PoButton type="button" className="btn-mini brand" disabled={update.isPending} onClick={() => void save()}>
              <i className="fa-solid fa-floppy-disk"></i> Salvar
            </PoButton>
            {cfg.helpUrl && (
              <a className="btn-mini ghost" href={cfg.helpUrl} target="_blank" rel="noreferrer">
                <i className="fa-solid fa-arrow-up-right-from-square"></i> Gerar token
              </a>
            )}
          </div>
        </div>
      )}
    </div>
  )
}

function nameOf(provider: string): string {
  return INTEGRATIONS.find((i) => i.provider === provider)?.name ?? provider
}

// ── MCP com token proprio (Figma, Postman, Notion...) ──────────────────────

function McpTokenRow({ row, projectId }: { row: McpCredentialDto; projectId?: string }) {
  const toast = useToast()
  const confirm = useConfirm()
  const update = useUpdateMySettings(projectId)
  const test = useTestMcpCredential(projectId)
  const [open, setOpen] = useState(false)
  const [token, setToken] = useState('')
  const [expiresAt, setExpiresAt] = useState(row.expiresAt ? row.expiresAt.slice(0, 10) : '')
  const [result, setResult] = useState<TestConnectionResult | null>(null)
  const status = STATUS[row.status] ?? STATUS.missing

  const save = async () => {
    const typed = token.trim()
    if (!typed && !row.configured) {
      toast.error('Informe o token', `Cole o token do ${row.name} para salvar.`)
      return
    }
    try {
      await update.mutateAsync({
        mcpServers: [{ mcpServerId: row.mcpServerId, apiToken: typed || null, expiresAt: expiresAt || null, setExpiresAt: true }],
      })
      setToken('')
      setOpen(false)
      toast.success('Token salvo', `O MCP ${row.name} passa a usar este token.`)
    } catch (e) {
      toast.error('Falha ao salvar', errMessage(e))
    }
  }

  const remove = async () => {
    const ok = await confirm({
      title: `Remover token do ${row.name}`,
      message: 'O MCP deixa de ser chamado até um novo token ser cadastrado.',
      confirmLabel: 'Remover',
      tone: 'danger',
      icon: 'fa-trash',
    })
    if (!ok) return
    try {
      await update.mutateAsync({ mcpServers: [{ mcpServerId: row.mcpServerId, remove: true }] })
      toast.success('Token removido')
    } catch (e) {
      toast.error('Falha ao remover', errMessage(e))
    }
  }

  const runTest = async () => {
    setResult(null)
    try {
      setResult(await test.mutateAsync({ mcpServerId: row.mcpServerId, apiToken: token.trim() || null }))
    } catch (e) {
      setResult({ ok: false, message: errMessage(e) })
    }
  }

  return (
    <div className="pset-row" style={{ flexWrap: 'wrap' }}>
      <div className="pset-main">
        <div className="pset-label" style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
          <i className="fa-solid fa-plug"></i> {row.name} <span className={`pset-chip ${status.tone}`}>{status.label}</span>
        </div>
        <div className="pset-desc">
          {row.configured
            ? `Token •••• ${row.tokenLast4 ?? ''} · ${row.expiresAt ? `válido até ${day(row.expiresAt)}` : 'sem validade informada'}`
            : 'Nenhum token cadastrado. Sem ele o MCP não é chamado.'}
        </div>
        <TestResult result={result} />
      </div>
      <div className="pset-right">
        <PoButton type="button" className="btn-mini ghost" disabled={test.isPending || (!row.configured && !token.trim())} onClick={() => void runTest()}>
          <i className={`fa-solid ${test.isPending ? 'fa-spinner fa-spin' : 'fa-plug'}`}></i> Testar
        </PoButton>
        <PoButton type="button" className="btn-mini brand" onClick={() => setOpen((v) => !v)}>
          <i className="fa-solid fa-key"></i> {row.configured ? 'Atualizar' : 'Cadastrar'}
        </PoButton>
        {row.configured && (
          <PoButton type="button" className="btn-mini ghost" disabled={update.isPending} onClick={() => void remove()} title="Remover token">
            <i className="fa-solid fa-trash"></i>
          </PoButton>
        )}
      </div>
      {open && (
        <div style={{ flexBasis: '100%', display: 'flex', gap: 12, flexWrap: 'wrap', alignItems: 'flex-end', marginTop: 10 }}>
          <TokenField
            label="Token"
            value={token}
            placeholder={row.configured ? `•••• ${row.tokenLast4 ?? ''}: deixe em branco para manter` : 'Cole o token'}
            onChange={setToken}
          />
          <div className="cfg-field" style={{ flex: '0 1 170px' }}>
            <label className="form-label">Validade</label>
            <PoInput className="form-input" type="date" value={expiresAt} onChange={(e) => setExpiresAt(e.target.value)} />
          </div>
          <PoButton type="button" className="btn-mini brand" disabled={update.isPending} onClick={() => void save()}>
            <i className="fa-solid fa-floppy-disk"></i> Salvar
          </PoButton>
          {row.helpUrl && (
            <a className="btn-mini ghost" href={row.helpUrl} target="_blank" rel="noreferrer">
              <i className="fa-solid fa-arrow-up-right-from-square"></i> Gerar token
            </a>
          )}
        </div>
      )}
    </div>
  )
}

export function McpCredentialsModule({ projectId }: { projectId?: string }) {
  const settings = useMySettings(projectId)
  const mcps = useMyMcpCredentials(projectId)
  const mcpRows = mcps.data ?? []
  const tokenRows = mcpRows.filter((m) => !m.fallbackIntegration || !INTEGRATION_KEYS.has(m.fallbackIntegration))
  const ready = !!settings.data

  return (
    <>
      <div className="pset-card" style={{ marginBottom: 14 }}>
        <div className="pset-row">
          <div className="pset-main">
            <div className="pset-label">Integrações</div>
            <div className="pset-desc">
              Rastreador e repositório. A mesma credencial serve às tools do orquestrador e aos MCPs ligados à integração.
            </div>
          </div>
        </div>
        {!ready && <div className="pset-row"><div className="pset-val">{settings.isError ? 'Não foi possível carregar.' : 'Carregando…'}</div></div>}
        {ready && INTEGRATIONS.map((cfg) => (
          <IntegrationRow
            key={`${cfg.key}-${settings.data?.tracker?.provider ?? ''}-${settings.data?.repository?.provider ?? ''}`}
            cfg={cfg}
            settings={settings.data}
            mcps={mcpRows}
            projectId={projectId}
          />
        ))}
      </div>

      <div className="pset-card">
        <div className="pset-row">
          <div className="pset-main">
            <div className="pset-label">MCPs com token próprio</div>
            <div className="pset-desc">MCPs ativos que pedem um token só deles. Informe a validade para ser avisado no sino antes de vencer.</div>
          </div>
        </div>
        {mcps.isLoading && <div className="pset-row"><div className="pset-val">Carregando…</div></div>}
        {mcps.data && tokenRows.length === 0 && (
          <div className="pset-row">
            <div className="pset-main">
              <div className="pset-desc">Nenhum MCP ativo pede token próprio neste projeto.</div>
            </div>
          </div>
        )}
        {tokenRows.map((row) => <McpTokenRow key={row.mcpServerId} row={row} projectId={projectId} />)}
      </div>
    </>
  )
}
