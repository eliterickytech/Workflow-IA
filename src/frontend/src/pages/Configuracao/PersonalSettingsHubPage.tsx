import { PoBreadcrumb, PoButton, PoInput } from '../../components/po/Controls'
// PersonalSettingsHubPage — hub de Configuracao pessoal (substitui o wizard
// RIC-17). Layout de sub-nav lateral + cards editaveis por secao, alinhado ao
// resto do app. Secoes: Conta, Ambiente, IA & Integracoes, Notificacoes,
// Seguranca. O escopo e sempre o projeto do usuario (myProjects[0]); um unico
// projeto por vez. PATs/tokens vao em claro no PUT, sao cifrados no backend e
// nunca voltam em claro (so *Configured + *Last4).
import { useEffect, useMemo, useRef, useState } from 'react'
import { FolderPicker } from '../../components/widgets/FolderPicker'
import { ChangeMyPasswordModal } from '../../components/layout/ChangeMyPasswordModal'
import { useAuth } from '../../lib/auth'
import { useChrome } from '../../lib/chrome'
import { useMySettings, useUpdateMySettings } from '../../hooks/useUserSettings'
import { useToolPaths, useSetToolPaths } from '../../hooks/usePreflight'
import { useMyProjects, useSubProjects } from '../../hooks/useActivities'
import { useTechnologies } from '../../hooks/useTechnologies'
import { LlmProvidersModule } from '../../components/settings/LlmProvidersModule'
import { HarnessTokenCard } from '../../components/settings/HarnessTokenCard'
import { McpCredentialsModule } from '../../components/settings/McpCredentialsModule'
import { useLlmCliStatus } from '../../hooks/useLlmProviders'
import { useToast } from '../../components/feedback/Feedback'
import type {
  TechnologyDto,
  UpdateUserSettingsRequest,
} from '../../types/api'

const AV_COLORS = ['#f59e0b', '#3b82f6', '#8b5cf6', '#14b8a6', '#ec4899', '#10b981', '#6366f1', '#ef4444']

const SECTIONS = [
  { id: 'conta', label: 'Conta', icon: 'fa-user' },
  { id: 'subprojetos', label: 'Subprojetos', icon: 'fa-folder-tree' },
  { id: 'ambiente', label: 'Ambiente', icon: 'fa-terminal' },
  { id: 'integracoes', label: 'IA & Integrações', icon: 'fa-microchip' },
  { id: 'mcps', label: 'MCPs', icon: 'fa-plug' },
  { id: 'seguranca', label: 'Segurança', icon: 'fa-shield-halved' },
]

// Ferramentas cujos caminhos o usuario preenche manualmente (RIC-169). As chaves
// batem com os nomes usados pelo resolvedor de CLI (minusculo). Os caminhos das CLIs de
// IA sao gravados em users.projects[].llmProviders[].resolvedPath (fonte unica para invocar
// a LLM); node/dotnet/git ficam em users.resolvedToolPaths.
// `accepts` reproduz a lista fechada do CliToolCatalog: o backend recusa qualquer outro
// binario de mesmo nome (ex.: o copilot.bat embarcado pela extensao do VS Code).
const ENV_TOOLS = [
  { key: 'node', label: 'Node.js', hint: 'ex.: C:\\nvm4w\\nodejs\\node.exe', accepts: '', icon: 'fa-brands fa-node-js', color: '#539e43' },
  { key: 'dotnet', label: '.NET SDK', hint: 'ex.: C:\\Program Files\\dotnet\\dotnet.exe', accepts: '', icon: 'fa-brands fa-microsoft', color: '#512bd4' },
  { key: 'git', label: 'Git', hint: 'ex.: C:\\Program Files\\Git\\cmd\\git.exe', accepts: '', icon: 'fa-brands fa-git-alt', color: '#f05133' },
  { key: 'claude', label: 'Claude CLI', hint: 'ex.: ...\\claude.exe', accepts: 'claude.exe', icon: 'fa-solid fa-star-of-life', color: '#d97757' },
  { key: 'copilot', label: 'GitHub Copilot CLI', hint: 'ex.: ...\\nodejs\\copilot.cmd', accepts: 'copilot.cmd', icon: 'fa-brands fa-github', color: '#8250df' },
  { key: 'codex', label: 'Codex CLI', hint: 'ex.: ...\\codex.cmd', accepts: 'codex.cmd', icon: 'fa-solid fa-circle-nodes', color: '#10a37f' },
  { key: 'kiro', label: 'Kiro CLI', hint: 'ex.: ...\\Kiro-Cli\\kiro-cli.exe', accepts: 'kiro-cli.exe', icon: 'fa-solid fa-robot', color: '#9046ff' },
  { key: 'gemini', label: 'Gemini CLI', hint: 'ex.: ...\\gemini.exe', accepts: 'gemini.exe ou gemini.cmd', icon: 'fa-solid fa-diamond', color: '#4285f4' },
] as const

function joinPath(base: string, name: string): string {
  const b = base.trim()
  if (!b) return ''
  const sep = b.includes('\\') ? '\\' : '/'
  return b.replace(/[\\/]+$/, '') + sep + name
}

function absoluteOrUndefined(v: string | undefined): string | undefined {
  const t = (v ?? '').trim()
  if (!t) return undefined
  return /^[a-zA-Z]:[\\/]/.test(t) || t.startsWith('\\\\') || t.startsWith('/') ? t : undefined
}

function errMessage(e: unknown): string {
  const err = e as { response?: { data?: { message?: string; errors?: Array<{ errorMessage: string }> } } }
  return err.response?.data?.errors?.[0]?.errorMessage
    ?? err.response?.data?.message
    ?? 'Falha na operação.'
}

export function PersonalSettingsHubPage() {
  const { user, isAdmin, refreshUser } = useAuth()
  const { tweaks, setTweak } = useChrome()

  const { data: myProjects } = useMyProjects()
  const [selectedProjectId, setSelectedProjectId] = useState<string | undefined>(undefined)
  useEffect(() => {
    if (!selectedProjectId && myProjects && myProjects.length > 0)
      setSelectedProjectId(myProjects[0].projectId)
  }, [myProjects, selectedProjectId])

  const { data, isLoading, isError } = useMySettings(selectedProjectId)
  const update = useUpdateMySettings(selectedProjectId)
  const { data: subprojects } = useSubProjects(selectedProjectId)
  const { data: technologies } = useTechnologies(true)

  // O endpoint devolve ativos e inativos (a tela de Subprojetos precisa dos dois).
  // Aqui so mapeamos caminhos de subprojeto em uso, entao filtramos por isActive.
  const activeSubprojects = useMemo(
    () => (subprojects ?? []).filter((sp) => sp.isActive),
    [subprojects],
  )

  const techById = useMemo(() => {
    const m = new Map<string, TechnologyDto>()
    ;(technologies ?? []).forEach((t) => m.set(t.id, t))
    return m
  }, [technologies])

  const [activeSection, setActiveSection] = useState('conta')
  const toast = useToast()
  const [pwdOpen, setPwdOpen] = useState(false)

  // Passo 1 — caminhos por subProjectId (+ caminho base)
  const [basePath, setBasePath] = useState('')
  const [pathById, setPathById] = useState<Record<string, string>>({})
  const [manualIds, setManualIds] = useState<Set<string>>(new Set())

  /**
   * Subprojeto marcado como CENTRALIZADOR de IA — onde `.ai/` e `data/` moram (RIC-235).
   * Guarda um id so: ligar um desliga os outros, que e o que o backend tambem garante.
   */
  const [defaultAiId, setDefaultAiId] = useState<string | null>(null)
  const [pickerFor, setPickerFor] = useState<string | null>(null)

  // Ambiente — caminhos das ferramentas preenchidos manualmente (RIC-169)
  const { data: toolPathsData } = useToolPaths()
  const setToolPaths = useSetToolPaths()
  const [toolPathValues, setToolPathValues] = useState<Record<string, string>>({})
  useEffect(() => {
    if (!toolPathsData) return
    const map: Record<string, string> = {}
    for (const it of toolPathsData.items) map[it.tool] = it.path ?? ''
    setToolPathValues(map)
  }, [toolPathsData])

  // As CLIs de IA listadas aqui sao SO as liberadas ao usuario (users.llmProviders).
  // O endpoint de status ja devolve apenas as concedidas; node/dotnet/git sao sempre exibidos
  // porque nao pertencem a nenhum provider.
  const { data: grantedCliStatus } = useLlmCliStatus(selectedProjectId)
  const visibleEnvTools = useMemo(() => {
    const granted = new Set(
      (grantedCliStatus ?? []).map((p) => p.cliTool ?? '').filter(Boolean),
    )
    return ENV_TOOLS.filter((t) => !t.accepts || granted.has(t.key))
  }, [grantedCliStatus])

  const hydratedRef = useRef(false)
  useEffect(() => {
    if (!data || hydratedRef.current) return
    hydratedRef.current = true
    const saved: Record<string, string> = {}
    const manual = new Set<string>()
    let defaultAi: string | null = null
    data.subProjectPaths.forEach((p) => {
      if (!p.subProjectId) return
      saved[p.subProjectId] = p.path
      manual.add(p.subProjectId)
      if (p.isDefaultForAI) defaultAi = p.subProjectId
    })
    setPathById(saved)
    setManualIds(manual)
    setDefaultAiId(defaultAi)
  }, [data])

  useEffect(() => {
    hydratedRef.current = false
    setBasePath(''); setPathById({}); setManualIds(new Set())
  }, [selectedProjectId])

  // Scrollspy: destaca a secao visivel na sub-nav.
  useEffect(() => {
    const els = SECTIONS.map((s) => document.getElementById(s.id)).filter((e): e is HTMLElement => !!e)
    if (els.length === 0) return
    const obs = new IntersectionObserver(
      (entries) => {
        const visible = entries.filter((e) => e.isIntersecting).sort((a, b) => b.intersectionRatio - a.intersectionRatio)
        if (visible[0]) setActiveSection(visible[0].target.id)
      },
      { rootMargin: '-45% 0px -50% 0px', threshold: [0, 0.1, 0.5, 1] },
    )
    els.forEach((el) => obs.observe(el))
    return () => obs.disconnect()
  }, [isLoading, isAdmin])

  const onBaseChange = (v: string) => {
    setBasePath(v)
    setPathById((prev) => {
      const next = { ...prev }
      for (const sp of activeSubprojects) {
        if (!manualIds.has(sp.id)) next[sp.id] = joinPath(v, sp.name)
      }
      return next
    })
  }
  const editRowPath = (id: string, v: string) => {
    setManualIds((s) => new Set(s).add(id))
    setPathById((p) => ({ ...p, [id]: v }))
  }

  const flash = (kind: 'ok' | 'err', msg: string) => {
    if (kind === 'ok') toast.success('Configuração salva', msg)
    else toast.error('Falha ao salvar', msg)
  }

  const saveSection = async (payload: UpdateUserSettingsRequest, okMsg: string) => {
    try {
      await update.mutateAsync(payload)
      await refreshUser()
      flash('ok', okMsg)
    } catch (e) {
      flash('err', errMessage(e))
    }
  }

  const savePaths = () => {
    const subProjectPaths = Object.entries(pathById)
      .filter(([, v]) => v.trim())
      .map(([subProjectId, path]) => ({
        subProjectId,
        path: path.trim(),
        isDefaultForAI: subProjectId === defaultAiId,
      }))
    saveSection({ subProjectPaths }, 'Caminhos dos subprojetos salvos.')
  }

  const saveToolPaths = async () => {
    const dict: Record<string, string | null> = {}
    for (const t of visibleEnvTools) {
      const val = (toolPathValues[t.key] ?? '').trim()
      dict[t.key] = val ? val : null
    }
    try {
      await setToolPaths.mutateAsync(dict)
      flash('ok', 'Caminhos das ferramentas salvos.')
    } catch (e) {
      flash('err', errMessage(e))
    }
  }

  const goto = (id: string) => {
    setActiveSection(id)
    document.getElementById(id)?.scrollIntoView({ behavior: 'smooth', block: 'start' })
  }

  const displayName = user?.displayName ?? 'Usuário'
  const activeProjectName = myProjects?.find((p) => p.projectId === selectedProjectId)?.projectName
    ?? myProjects?.[0]?.projectName ?? '—'

  return (
    <div className="pset">
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>Sistema</li>
          <li>Configurações</li>
          <li>Pessoal</li>
        </PoBreadcrumb>
        <h1 className="page-h1">Configuração pessoal</h1>
        <p className="pset-sub">Sua conta, o ambiente de trabalho e as preferências — tudo em um só lugar.</p>
      </div>

      <div className="pset-grid">
        <nav className="pset-nav" aria-label="Seções">
          {SECTIONS.map((s) => (
            <a
              key={s.id}
              className={`pset-nav-a${activeSection === s.id ? ' active' : ''}`}
              onClick={() => goto(s.id)}
            >
              <span className="pset-nav-ic"><i className={`fa-solid ${s.icon}`}></i></span>
              {s.label}
              {s.id === 'mcps' && (!data?.tracker?.patConfigured || !data?.repository?.patConfigured) && <span className="pset-nav-badge">!</span>}
            </a>
          ))}
        </nav>

        <div className="pset-content">
          {isError && (
            <div className="modal-warn" style={{ marginBottom: 16 }}>
              <i className="fa-solid fa-triangle-exclamation"></i> Não foi possível carregar sua configuração. A API está no ar?
            </div>
          )}

          {/* ── Conta ─────────────────────────────────────────────── */}
          <section className="pset-sec" id="conta">
            <div className="pset-sec-head">
              <span className="pset-sec-ic"><i className="fa-solid fa-user"></i></span>
              <div>
                <h2 className="pset-sec-title">Conta</h2>
                <p className="pset-sec-desc">Seus dados de identidade e as preferências de exibição.</p>
              </div>
            </div>
            <div className="pset-card">
              <div className="pset-row">
                <div className="pset-main">
                  <div className="pset-label">Nome</div>
                  <div className="pset-val">{displayName}</div>
                </div>
                <div className="pset-right">
                  <span className="pset-chip muted">somente leitura</span>
                </div>
              </div>
              <div className="pset-row">
                <div className="pset-main">
                  <div className="pset-label">E-mail</div>
                  <div className="pset-val">{user?.email ?? '—'}</div>
                </div>
                <div className="pset-right"><span className="pset-chip muted">somente leitura</span></div>
              </div>
              <div className="pset-row">
                <div className="pset-main">
                  <div className="pset-label">Perfil</div>
                  <div className="pset-val">{user?.roles?.[0]?.name ?? '—'}</div>
                </div>
                <div className="pset-right"><span className="pset-chip info">acesso</span></div>
              </div>
              <div className="pset-row">
                <div className="pset-main">
                  <div className="pset-label">Idioma</div>
                  <div className="pset-val">Português (Brasil)</div>
                </div>
                <div className="pset-right"><span className="pset-chip muted">padrão</span></div>
              </div>
              <div className="pset-row">
                <div className="pset-main">
                  <div className="pset-label">Tema</div>
                  <div className="pset-val">Aparência da interface</div>
                </div>
                <div className="pset-right">
                  <div className="pset-theme">
                    <PoButton type="button" className={!tweaks.dark ? 'on' : ''} onClick={() => setTweak('dark', false)}>
                      <i className="fa-solid fa-sun"></i> Claro
                    </PoButton>
                    <PoButton type="button" className={tweaks.dark ? 'on' : ''} onClick={() => setTweak('dark', true)}>
                      <i className="fa-solid fa-moon"></i> Escuro
                    </PoButton>
                  </div>
                </div>
              </div>
              <div className="pset-row">
                <div className="pset-main">
                  <div className="pset-label">Projeto ativo</div>
                  <div className="pset-val">{activeProjectName}</div>
                  <div className="pset-desc">O produto trabalha com um projeto por vez.</div>
                </div>
                <div className="pset-right"><span className="pset-chip ok">vinculado</span></div>
              </div>
            </div>
          </section>

          {/* ── Subprojetos ──────────────────────────────────────── */}
          <section className="pset-sec" id="subprojetos">
            <div className="pset-sec-head">
              <span className="pset-sec-ic"><i className="fa-solid fa-folder-tree"></i></span>
              <div>
                <h2 className="pset-sec-title">Subprojetos</h2>
                <p className="pset-sec-desc">Onde cada repositório está clonado na sua máquina.</p>
              </div>
            </div>

            <div className="pset-card">
              <div className="pset-card-top">
                <i className="fa-solid fa-folder"></i> <b>Caminhos dos subprojetos</b>
                <PoButton type="button" className="btn-mini brand u-ml-auto" onClick={savePaths} disabled={update.isPending}>
                  <i className="fa-solid fa-check"></i> Salvar
                </PoButton>
              </div>
              <div className="pset-card-body">
                <div className="cfg-base">
                  <i className="fa-solid fa-folder"></i>
                  <PoInput
                    value={basePath}
                    placeholder="Caminho base — ex.: C:\dev\totvs ou ~/dev/totvs"
                    onChange={(e) => onBaseChange(e.target.value)}
                  />
                  <PoButton type="button" className="btn-mini ghost" onClick={() => setPickerFor('__base__')} title="Procurar pasta base">
                    <i className="fa-solid fa-folder-open"></i> Procurar
                  </PoButton>
                </div>

                {activeSubprojects.length === 0 && (
                  <div className="u-empty-cell">
                    Nenhum subprojeto ativo neste projeto. Cadastre ou reative em <b>Subprojetos</b> antes de mapear os caminhos.
                  </div>
                )}

                {activeSubprojects.map((sp, i) => {
                  const tech = sp.technologyId ? techById.get(sp.technologyId) : undefined
                  const bg = tech?.color || AV_COLORS[i % AV_COLORS.length]
                  const icon = tech?.icon || 'fa-cube'
                  return (
                    <div key={sp.id} className="cfg-sub">
                      <span className="cfg-sub-av" style={{ background: bg }}><i className={`fa-solid ${icon}`}></i></span>
                      <div className="cfg-sub-meta">
                        <b>{sp.displayName ?? sp.name}</b>
                        <small>{tech?.name ?? sp.slug ?? '—'}</small>
                      </div>
                      <div className="cfg-sub-path">
                        <PoInput
                          className="form-input mono"
                          value={pathById[sp.id] ?? ''}
                          placeholder={`ex.: C:\\dev\\totvs\\${sp.name}`}
                          onChange={(e) => editRowPath(sp.id, e.target.value)}
                        />
                        <PoButton type="button" className="btn-mini ghost" onClick={() => setPickerFor(sp.id)} title="Procurar pasta">
                          <i className="fa-solid fa-folder-open"></i>
                        </PoButton>
                        <PoButton
                          type="button"
                          className={`btn-mini ${defaultAiId === sp.id ? 'brand' : 'ghost'}`}
                          onClick={() => setDefaultAiId(defaultAiId === sp.id ? null : sp.id)}
                          aria-pressed={defaultAiId === sp.id}
                          title={
                            defaultAiId === sp.id
                              ? 'Este e o repositorio centralizador de IA (.ai/ e data/). Clique para desmarcar.'
                              : 'Marcar como repositorio centralizador de IA (.ai/ e data/). Desmarca o atual.'
                          }
                        >
                          <i className={`fa-solid ${defaultAiId === sp.id ? 'fa-toggle-on' : 'fa-toggle-off'}`}></i>
                          <span className="u-ml-4">IA</span>
                        </PoButton>
                      </div>
                    </div>
                  )
                })}
              </div>
            </div>

          </section>

          {/* ── Ambiente ─────────────────────────────────────────── */}
          <section className="pset-sec" id="ambiente">
            <div className="pset-sec-head">
              <span className="pset-sec-ic"><i className="fa-solid fa-terminal"></i></span>
              <div>
                <h2 className="pset-sec-title">Ambiente</h2>
                <p className="pset-sec-desc">Caminhos dos executáveis nesta máquina — é daqui que o orquestrador roda as CLIs (Node, .NET, Git e as CLIs de IA). Para as CLIs de IA só o executável oficial é aceito; homônimos embarcados por outros produtos são recusados.</p>
              </div>
            </div>

            <div className="pset-card">
              <div className="pset-card-top">
                <i className="fa-solid fa-terminal"></i> <b>Caminhos das ferramentas</b>
                <PoButton type="button" className="btn-mini brand u-ml-auto" onClick={saveToolPaths} disabled={setToolPaths.isPending}>
                  <i className="fa-solid fa-check"></i> Salvar
                </PoButton>
              </div>
              <div className="pset-card-body">
                {visibleEnvTools.map((t) => (
                  <div key={t.key} className="cfg-sub">
                    <span className="cfg-sub-av" style={{ background: t.color }}><i className={t.icon}></i></span>
                    <div className="cfg-sub-meta">
                      <b>{t.label}</b>
                      <small>{t.accepts ? `${t.key} · aceita ${t.accepts}` : t.key}</small>
                    </div>
                    <div className="cfg-sub-path">
                      <PoInput
                        className="form-input mono"
                        value={toolPathValues[t.key] ?? ''}
                        placeholder={t.hint}
                        onChange={(e) => setToolPathValues((prev) => ({ ...prev, [t.key]: e.target.value }))}
                      />
                    </div>
                  </div>
                ))}
              </div>
            </div>
          </section>

          {/* ── IA & Integracoes ─────────────────────────────────── */}
          <section className="pset-sec" id="integracoes">
            <div className="pset-sec-head">
              <span className="pset-sec-ic"><i className="fa-solid fa-microchip"></i></span>
              <div>
                <h2 className="pset-sec-title">IA &amp; Integrações</h2>
                <p className="pset-sec-desc">Tokens de provedores LLM — sempre criptografados; nunca voltam em claro.</p>
              </div>
            </div>

            <LlmProvidersModule projectId={selectedProjectId} canEnableProviders={isAdmin} onProviderEnabled={refreshUser} />
          </section>

          {/* ── MCPs ─────────────────────────────────────────────── */}
          <section className="pset-sec" id="mcps">
            <div className="pset-sec-head">
              <span className="pset-sec-ic"><i className="fa-solid fa-plug"></i></span>
              <div>
                <h2 className="pset-sec-title">MCPs</h2>
                <p className="pset-sec-desc">
                  Todas as credenciais num lugar só: rastreador, repositório e os MCPs ativos que pedem token. Ficam
                  criptografadas no banco e é de lá que as tools e os MCPs as leem; nunca voltam em claro.
                </p>
              </div>
            </div>

            <McpCredentialsModule projectId={selectedProjectId} />
          </section>

          {/* ── Seguranca ────────────────────────────────────────── */}
          <section className="pset-sec" id="seguranca">
            <div className="pset-sec-head">
              <span className="pset-sec-ic"><i className="fa-solid fa-shield-halved"></i></span>
              <div>
                <h2 className="pset-sec-title">Segurança</h2>
                <p className="pset-sec-desc">Senha, forma de autenticação e o token que autentica o harness.</p>
              </div>
            </div>
            <div className="pset-card">
              <div className="pset-row">
                <div className="pset-main">
                  <div className="pset-label">Senha</div>
                  <div className="pset-val">Defina uma nova senha de acesso</div>
                </div>
                <div className="pset-right">
                  <PoButton type="button" className="btn-mini ghost" onClick={() => setPwdOpen(true)}>
                    <i className="fa-solid fa-key"></i> Alterar senha
                  </PoButton>
                </div>
              </div>
              <div className="pset-row">
                <div className="pset-main">
                  <div className="pset-label">Autenticação</div>
                  <div className="pset-val">Login por e-mail e senha</div>
                  <div className="pset-desc">SSO corporativo (TOTVS) chega depois.</div>
                </div>
                <div className="pset-right"><span className="pset-chip muted">local</span></div>
              </div>
            </div>
            <HarnessTokenCard />
          </section>
        </div>
      </div>

      <FolderPicker
        open={pickerFor !== null}
        initialPath={absoluteOrUndefined(pickerFor === '__base__' ? basePath : pickerFor ? pathById[pickerFor] : undefined)}
        onClose={() => setPickerFor(null)}
        onSelect={(rel) => {
          if (pickerFor === '__base__') onBaseChange(rel)
          else if (pickerFor) editRowPath(pickerFor, rel)
          setPickerFor(null)
        }}
      />

      {pwdOpen && <ChangeMyPasswordModal onClose={() => setPwdOpen(false)} />}
    </div>
  )
}
