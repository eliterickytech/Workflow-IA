import { PoTabs, PoBreadcrumb, PoInput, PoButton, PoTextarea } from '../../components/po/Controls'
import { useRef, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../../lib/api'
import { useAuth } from '../../lib/auth'
import { renderMarkdownBody } from '../../lib/markdown'
import { useConfirm, useToast } from '../../components/feedback/Feedback'
import '../../styles/spec-assistant.css'

type Mode = 'negocio' | 'tecnico'
const MODE_INT: Record<Mode, number> = { negocio: 1, tecnico: 2 }

interface TurnMessage { role: 'po' | 'assistant'; content: string }

interface SpecTurnResponse {
  message: string
  artifact: string
  certainty: number
  ready: boolean
  sources: { title: string; source: string; lane: string }[]
  issueLoaded?: { key: string; summary: string; commentCount: number } | null
  issueError?: string | null
  cliSessionId?: string | null
  cliTool?: string | null
  cliArtifactHash?: string | null
}

/**
 * Sessao de conversa da CLI que sustenta a entrevista. Devolvida a cada turno e reenviada
 * no proximo: e o que permite mandar so a fala nova da PO em vez da conversa inteira, que
 * crescia ate estourar o limite da linha de comando (RIC-173).
 */
interface CliSessionState { id: string; tool: string; artifactHash: string | null }

interface SpecPublicationDto {
  version: string
  publishedAt: string
  publishedByName: string | null
  certainty: number
  pendingCount: number
}

interface SpecRefinementDto {
  id: string
  issueKey: string | null
  mode: number
  status: number
  certainty: number
  ready: boolean
  conversation: { role: string; content: string; at: string }[]
  artifact: string
  version: string
  publicationCount: number
  publications: SpecPublicationDto[]
  trackerUrl: string | null
  trackerDescriptionHash: string | null
  updatedAt: string
  cliSessionId?: string | null
  cliTool?: string | null
  cliArtifactHash?: string | null
}

interface JiraIssueStateDto {
  found: boolean
  summary: string | null
  status: string | null
  commentCount: number
  descriptionHash: string | null
}

interface SpecPublishOutcome {
  ok: boolean
  message: string | null
  version: string | null
  trackerUrl: string | null
  pendingCount: number
}

interface SpecSidebarItemDto {
  id: string
  issueKey: string | null
  mode: number
  status: number
  certainty: number
  ready: boolean
  isActive: boolean
  updatedAt: string
  sprintId: number | null
  sprintName: string | null
  sprintState: string | null
  /** RIC-235: o histórico passou a ser da EQUIPE, então a sessão precisa dizer de quem é. */
  createdBy: string | null
  createdByName: string | null
}

/** Iniciais do autor para o selo compacto da sidebar (a linha não comporta o nome inteiro). */
function authorInitials(name: string | null): string | null {
  if (!name) return null
  const parts = name.trim().split(/[\s@._-]+/).filter(Boolean)
  if (parts.length === 0) return null
  const first = parts[0][0] ?? ''
  const second = parts.length > 1 ? parts[1][0] ?? '' : ''
  return (first + second).toUpperCase()
}

const MODES: Record<Mode, { label: string; tag: string; desc: string; icon: string; color: string; file: string; quicks: string[] }> = {
  negocio: {
    label: 'Refinamento de Negócio',
    tag: 'Para POs',
    desc: 'Transforme uma ideia rasa em uma História de Usuário profunda: a IA entrevista você até ter 100% de certeza, e monta a especificação no padrão do Jira.',
    icon: 'fa-user-pen',
    color: '#2560e0',
    file: 'historia-de-usuario.md',
    quicks: [
      'Tela de boas-vindas que dispara a integração de Empresas e Pessoas automaticamente',
      'Exportação do painel de acompanhamento em CSV com filtros aplicados',
      'Nova permissão por perfil para aprovar movimentações de headcount',
    ],
  },
  tecnico: {
    label: 'Refinamento Técnico',
    tag: 'Para o time',
    desc: 'Parta da especificação de negócio e chegue ao pacote SDD executável (spec, plan, tasks e progress): repositórios impactados, contratos, migrations e ordem dos PRs.',
    icon: 'fa-drafting-compass',
    color: '#8a2be2',
    file: 'pacote-sdd.md',
    quicks: [
      'Nova rotina de exportação no worker-product lendo dashboards por projeto',
      'Endpoint de aprovação em massa na Management API com auditoria',
    ],
  },
}

/** Divide o artefato pelos marcadores `<!-- arquivo: X -->` (pacote SDD). */
function splitArtifactFiles(artifact: string, defaultName: string): { name: string; content: string }[] {
  const re = /<!--\s*arquivo:\s*(.+?)\s*-->/g
  const parts: { name: string; content: string }[] = []
  let match: RegExpExecArray | null
  let last: { name: string; start: number } | null = null
  while ((match = re.exec(artifact)) !== null) {
    if (last) parts.push({ name: last.name, content: artifact.slice(last.start, match.index).trim() })
    last = { name: match[1], start: match.index + match[0].length }
  }
  if (last) parts.push({ name: last.name, content: artifact.slice(last.start).trim() })
  return parts.length > 0 ? parts : [{ name: defaultName, content: artifact }]
}

const ISSUE_KEY_RE = /^[A-Za-z][A-Za-z0-9_]*-\d+$/

const LEGACY_FOOTER_RE =
  /\n+(?:-{3,}[ \t]*\n+)?[^\n]*efetuou a publica\S+ da especifica\S+[^\n]*\n+[^\n]*pend\S+\(s\) em aberto[^\n]*(?:\n+(?:-{3,}[ \t]*\n+)?[^\n]*da especifica\S+\.?[ \t]*)?\s*$/i

const AI_REVISION_HISTORY_RE =
  /\n{0,2}^#{1,3}[ \t]*\S{0,4}[ \t]*Hist[oó]rico de Revis[oõ]es[ \t]*\r?\n(?:(?!^#{1,3}[ \t]).*(?:\r?\n|$))*/gim

const stripLegacyFooter = (artifact: string) =>
  artifact.replace(LEGACY_FOOTER_RE, '').replace(AI_REVISION_HISTORY_RE, '\n')

/** Historico de Revisoes REAL — mesma numeracao do chip de versao (semver das publicacoes). */
function buildRevisionHistoryMd(publications: SpecPublicationDto[]): string {
  if (publications.length === 0) return ''
  const rows = publications.map((p, i) => {
    const desc = `${i === 0 ? 'Criação inicial da especificação' : 'Atualização da especificação'} (${p.certainty}% de entendimento · ${p.pendingCount} pendência(s))`
    return `| v${p.version} | ${new Date(p.publishedAt).toLocaleDateString('pt-BR')} | ${p.publishedByName ?? 'usuário'} | ${desc} |`
  })
  return ['## 📜 Histórico de Revisões', '', '| Versão | Data | Autor | Descrição |', '|---|---|---|---|', ...rows].join('\n')
}

/**
 * Mensagens da IA de turnos antigos vinham "coladas" (frases e enumeracoes sem
 * quebra: "...confirmação.Faltam só dois pontos:1. Identificação..."). Abre
 * paragrafos nas fronteiras — SO para exibicao; o conteudo salvo fica intacto.
 */
function normalizeChatMarkdown(md: string): string {
  return md
    .replace(/(?<!\d)([:.!?])[ \t]*(\d{1,2})\.[ \t]/g, '$1\n\n$2. ')
    .replace(/([a-zà-úçõãéêôíú)"”])([.!?])(?=[A-ZÀ-Ú])/g, '$1$2\n\n')
    .replace(/\n{3,}/g, '\n\n')
}

/** Detalhe do toast de retomada — versao so aparece se ja houve publicacao. */
function resumeDetail(d: SpecRefinementDto): string {
  const base = `${d.conversation.length} mensagens`
  return d.publicationCount > 0 ? `${base} · v${d.version} publicada.` : `${base}.`
}

/** Linha da sidebar: UMA por ISSUE, agregando os refinamentos N e T. */
interface SpecIssueRow {
  key: string
  issueKey: string | null
  negocio: SpecSidebarItemDto | null
  tecnico: SpecSidebarItemDto | null
  updatedAt: string
  sprintId: number | null
  sprintName: string | null
  sprintState: string | null
  authorName: string | null
}

function buildIssueRows(items: SpecSidebarItemDto[]): SpecIssueRow[] {
  const map = new Map<string, SpecIssueRow>()
  for (const it of items) {
    const k = it.issueKey ?? `noissue-${it.id}`
    let row = map.get(k)
    if (!row) {
      row = {
        key: k, issueKey: it.issueKey, negocio: null, tecnico: null,
        updatedAt: it.updatedAt, sprintId: it.sprintId, sprintName: it.sprintName, sprintState: it.sprintState,
        authorName: it.createdByName,
      }
      map.set(k, row)
    }
    if (it.mode === 2) {
      if (!row.tecnico || it.updatedAt > row.tecnico.updatedAt) row.tecnico = it
    } else if (!row.negocio || it.updatedAt > row.negocio.updatedAt) {
      row.negocio = it
    }
    if (it.updatedAt > row.updatedAt) {
      row.updatedAt = it.updatedAt
      row.authorName = it.createdByName ?? row.authorName
    }
    row.authorName ??= it.createdByName
    if (!row.sprintState && it.sprintState) {
      row.sprintId = it.sprintId; row.sprintName = it.sprintName; row.sprintState = it.sprintState
    }
  }
  return [...map.values()].sort((a, b) => b.updatedAt.localeCompare(a.updatedAt))
}

/**
 * Icone do ciclo de vida da ISSUE (agregando N + T):
 * lapis ambar = so rascunho · meio-circulo azul = um dos dois publicado ·
 * check verde = negocio E tecnico publicados · ban vermelho = cancelada.
 */
function rowStatus(row: SpecIssueRow): { icon: string; color: string; label: string } {
  const modes = [row.negocio, row.tecnico].filter((m): m is SpecSidebarItemDto => !!m)
  if (modes.length > 0 && modes.every((m) => !m.isActive))
    return { icon: 'fa-ban', color: 'var(--st-failed)', label: 'Cancelada' }
  const pubN = !!row.negocio && row.negocio.isActive && row.negocio.status === 2
  const pubT = !!row.tecnico && row.tecnico.isActive && row.tecnico.status === 2
  if (pubN && pubT)
    return { icon: 'fa-circle-check', color: 'var(--st-done)', label: 'Refinada — negócio e técnico publicados' }
  if (pubN)
    return { icon: 'fa-circle-half-stroke', color: 'var(--tt-primary)', label: 'Negócio publicado · Técnico pendente' }
  if (pubT)
    return { icon: 'fa-circle-half-stroke', color: 'var(--tt-primary)', label: 'Técnico publicado · Negócio pendente' }
  return { icon: 'fa-pen', color: 'var(--st-retry)', label: 'Rascunho' }
}

/** Cor do chip N/T pelo estado daquele modo: verde = publicado; azul =
 * pronto (100%, aguardando publicacao); ambar = rascunho; vermelho = cancelado. */
function chipClass(it: SpecSidebarItemDto): string {
  if (!it.isActive) return 'off'
  if (it.status === 2) return 'pub'
  return it.ready || it.certainty >= 100 ? 'ready' : 'draft'
}

function chipTitle(it: SpecSidebarItemDto): string {
  const modeName = it.mode === 2 ? 'Técnico' : 'Negócio'
  const st = !it.isActive ? 'cancelado'
    : it.status === 2 ? 'publicado'
      : it.ready || it.certainty >= 100 ? 'pronto para publicar'
        : 'rascunho'
  return `${modeName} — ${st} · ${it.certainty}%`
}

/**
 * Agrupa por sprint da issue (Jira): ACTIVE -> "Sprint Atual"; a CLOSED mais
 * recente -> "Sprint Passada"; demais fechadas -> "Sprints Anteriores"; sem
 * sprint / sem ISSUE ao final. Grupos vazios nao aparecem.
 */
function groupSidebar(rows: SpecIssueRow[]): { label: string; hint?: string; rows: SpecIssueRow[] }[] {
  const actives = rows.filter((r) => r.sprintState === 'ACTIVE')
  const closed = rows.filter((r) => r.sprintState && r.sprintState !== 'ACTIVE')
  const lastClosedId = closed.reduce((max, r) => Math.max(max, r.sprintId ?? 0), 0)
  const past = closed.filter((r) => (r.sprintId ?? 0) === lastClosedId)
  const older = closed.filter((r) => (r.sprintId ?? 0) !== lastClosedId)
  const noSprint = rows.filter((r) => !r.sprintState && r.issueKey)
  const noIssue = rows.filter((r) => !r.issueKey)

  return [
    { label: 'Sprint Atual', hint: actives[0]?.sprintName ?? undefined, rows: actives },
    { label: 'Sprint Passada', hint: past[0]?.sprintName ?? undefined, rows: past },
    { label: 'Sprints Anteriores', rows: older },
    { label: 'Sem Sprint', rows: noSprint },
    { label: 'Sem ISSUE', rows: noIssue },
  ].filter((g) => g.rows.length > 0)
}

/**
 * Refinamento de ISSUE (Spec Assistant) — entrevista iterativa com artefato
 * vivo. Rascunhos persistem em spec_refinements (retomar sessão); publicação
 * atualiza a DESCRIÇÃO da issue no Jira em wiki markup, com gate de certeza
 * (<50% bloqueado · 50–99% consentimento · 100% direto) e versionamento semver.
 */
export function SpecAssistantPage() {
  const toast = useToast()
  const confirm = useConfirm()
  const { user } = useAuth()
  const userName = user?.displayName || user?.email || 'Usuário'
  const queryClient = useQueryClient()

  const sidebarQuery = useQuery({
    queryKey: ['spec-sidebar'],
    queryFn: async () => (await api.get<SpecSidebarItemDto[]>('/api/spec-assistant/refinements/sidebar')).data,
    staleTime: 60_000,
  })
  const refreshSidebar = () => void queryClient.invalidateQueries({ queryKey: ['spec-sidebar'] })

  const [mode, setMode] = useState<Mode | null>(null)
  const [messages, setMessages] = useState<TurnMessage[]>([])
  const [artifact, setArtifact] = useState('')
  const [certainty, setCertainty] = useState(0)
  const [ready, setReady] = useState(false)
  const [input, setInput] = useState('')
  const [activeFile, setActiveFile] = useState(0)
  const [copied, setCopied] = useState(false)
  const [sources, setSources] = useState<SpecTurnResponse['sources']>([])

  const [issueKeyInput, setIssueKeyInput] = useState('')
  const [boundIssue, setBoundIssue] = useState<{ key: string; summary?: string } | null>(null)
  const [refinementId, setRefinementId] = useState<string | null>(null)
  const [version, setVersion] = useState('0.0.0')
  const [published, setPublished] = useState(false)
  const [publications, setPublications] = useState<SpecPublicationDto[]>([])
  const [trackerUrl, setTrackerUrl] = useState<string | null>(null)
  const [autosave, setAutosave] = useState(true)
  const [savedAt, setSavedAt] = useState<Date | null>(null)
  const [lookupBusy, setLookupBusy] = useState(false)
  const [publishing, setPublishing] = useState(false)
  const [cliSession, setCliSession] = useState<CliSessionState | null>(null)

  const scrollRef = useRef<HTMLDivElement>(null)
  const scrollDown = () =>
    setTimeout(() => scrollRef.current?.scrollTo({ top: scrollRef.current.scrollHeight, behavior: 'smooth' }), 60)

  const saveDraft = async (state: {
    conversation: TurnMessage[]; artifact: string; certainty: number; ready: boolean
    cliSession?: CliSessionState | null
  }, opts?: { silent?: boolean; trackerDescriptionHash?: string | null }): Promise<string | null> => {
    if (!mode) return null
    const session = state.cliSession !== undefined ? state.cliSession : cliSession
    try {
      const res = await api.post<SpecRefinementDto>('/api/spec-assistant/refinements', {
        id: refinementId,
        issueKey: boundIssue?.key ?? null,
        mode: MODE_INT[mode],
        conversation: state.conversation.map((m) => ({ role: m.role, content: m.content, at: new Date().toISOString() })),
        artifact: state.artifact,
        certainty: state.certainty,
        ready: state.ready,
        trackerDescriptionHash: opts?.trackerDescriptionHash ?? null,
        cliSessionId: session?.id ?? null,
        cliTool: session?.tool ?? null,
        cliArtifactHash: session?.artifactHash ?? null,
      })
      setRefinementId(res.data.id)
      setVersion(res.data.version)
      setSavedAt(new Date())
      refreshSidebar()
      if (!opts?.silent) toast.success('Rascunho salvo', boundIssue ? `Vinculado à ${boundIssue.key}.` : 'Especificação sem ISSUE vinculada.')
      return res.data.id
    } catch {
      if (!opts?.silent) toast.error('Falha ao salvar', 'Não foi possível salvar o rascunho. Tente novamente.')
      return null
    }
  }

  const restoreDraft = (d: SpecRefinementDto) => {
    setMessages(d.conversation.map((m) => ({ role: m.role as 'po' | 'assistant', content: m.content })))
    setArtifact(stripLegacyFooter(d.artifact))
    setCertainty(d.certainty)
    setReady(d.ready)
    setRefinementId(d.id)
    setVersion(d.version)
    setPublished(d.publicationCount > 0)
    setPublications(d.publications ?? [])
    setTrackerUrl(d.trackerUrl)
    setBoundIssue(d.issueKey ? { key: d.issueKey } : null)
    setCliSession(d.cliSessionId && d.cliTool
      ? { id: d.cliSessionId, tool: d.cliTool, artifactHash: d.cliArtifactHash ?? null }
      : null)
    setActiveFile(0)
    setSources([])
    scrollDown()
  }

  /** Abre um refinamento clicado na sidebar (modo vem do proprio registro). */
  const openRefinement = async (it: SpecSidebarItemDto) => {
    if (turn.isPending || it.id === refinementId) return
    if (messages.length > 0) {
      const ok = await confirm({
        title: 'Abrir outro refinamento?',
        message: autosave
          ? <>A conversa atual já está salva (autosave ligado). Deseja abrir <b>{it.issueKey ?? 'o refinamento selecionado'}</b>?</>
          : <>A conversa atual pode ter alterações <b>não salvas</b> (autosave desligado). Deseja abrir <b>{it.issueKey ?? 'o refinamento selecionado'}</b> mesmo assim?</>,
        confirmLabel: 'Abrir',
        cancelLabel: 'Ficar aqui',
        tone: autosave ? 'default' : 'warn',
      })
      if (!ok) return
    }
    try {
      const res = await api.get<SpecRefinementDto>(`/api/spec-assistant/refinements/${it.id}`)
      setMode(res.data.mode === 2 ? 'tecnico' : 'negocio')
      restoreDraft(res.data)
      toast.success('Refinamento aberto', res.data.issueKey ?? 'Especificação sem ISSUE vinculada.')
    } catch {
      toast.error('Falha ao abrir', 'Não consegui carregar esse refinamento.')
    }
  }

  const turn = useMutation({
    mutationFn: async (vars: { conversation: TurnMessage[]; mode: Mode; artifact: string }) =>
      (await api.post<SpecTurnResponse>('/api/spec-assistant/turn', {
        mode: vars.mode,
        conversation: vars.conversation,
        artifact: vars.artifact,
        cliSessionId: cliSession?.id ?? null,
        cliTool: cliSession?.tool ?? null,
        cliArtifactHash: cliSession?.artifactHash ?? null,
      })).data,
    onSuccess: (res, { conversation }) => {
      const extra: TurnMessage[] = []
      if (res.issueLoaded) {
        setBoundIssue({ key: res.issueLoaded.key, summary: res.issueLoaded.summary })
        extra.push({
          role: 'assistant',
          content: `📎 **${res.issueLoaded.key} importada do Jira** — ${res.issueLoaded.summary} (${res.issueLoaded.commentCount} comentário${res.issueLoaded.commentCount === 1 ? '' : 's'})`,
        })
      }
      if (res.issueError) extra.push({ role: 'assistant', content: `⚠️ ${res.issueError}` })

      const nextMessages = [...conversation, ...extra, { role: 'assistant' as const, content: res.message }]
      const nextArtifact = res.artifact.trim() ? stripLegacyFooter(res.artifact) : artifact
      setMessages(nextMessages)
      setArtifact(nextArtifact)
      setCertainty(res.certainty)
      setReady(res.ready)
      setSources(res.sources ?? [])
      scrollDown()

      const nextSession: CliSessionState | null = res.cliSessionId && res.cliTool
        ? { id: res.cliSessionId, tool: res.cliTool, artifactHash: res.cliArtifactHash ?? null }
        : null
      setCliSession(nextSession)

      if (autosave) {
        void saveDraft(
          {
            conversation: nextMessages, artifact: nextArtifact,
            certainty: res.certainty, ready: res.ready, cliSession: nextSession,
          },
          { silent: true },
        )
      }
    },
    onError: () => {
      setMessages((m) => [...m, { role: 'assistant', content: 'Tive um problema neste turno. Pode reenviar a última mensagem?' }])
      toast.error('Falha no turno', 'A IA não respondeu. Reenvie a última mensagem.')
    },
  })

  const send = (text?: string) => {
    const content = (text ?? input).trim()
    if (!content || turn.isPending || !mode) return
    const next: TurnMessage[] = [...messages, { role: 'po' as const, content }]
    setMessages(next)
    setInput('')
    scrollDown()
    turn.mutate({ conversation: next, mode, artifact })
  }

  const fetchDraft = (key: string, m: Mode) =>
    api.get<SpecRefinementDto>('/api/spec-assistant/refinements/draft', { params: { issueKey: key, mode: MODE_INT[m] } })
      .then((r) => r.data).catch(() => null)

  const lookupIssue = async () => {
    const key = issueKeyInput.trim().toUpperCase()
    if (!ISSUE_KEY_RE.test(key)) {
      toast.warn('Chave inválida', 'Informe no formato PROJETO-123 (ex.: DRHOPERACAO-230).')
      return
    }
    setLookupBusy(true)
    try {
      const statePromise = api.get<JiraIssueStateDto>('/api/spec-assistant/issue-state', { params: { issueKey: key } })
        .then((r) => r.data).catch(() => null)

      let m = mode
      let draftRes: SpecRefinementDto | null
      let stateRes: JiraIssueStateDto | null
      if (m) {
        ;[draftRes, stateRes] = await Promise.all([fetchDraft(key, m), statePromise])
      } else {
        const [dn, dt, st] = await Promise.all([fetchDraft(key, 'negocio'), fetchDraft(key, 'tecnico'), statePromise])
        draftRes = [dn, dt].filter((d): d is SpecRefinementDto => !!d)
          .sort((a, b) => +new Date(b.updatedAt) - +new Date(a.updatedAt))[0] ?? null
        stateRes = st
        if (draftRes) {
          m = draftRes.mode === 2 ? 'tecnico' : 'negocio'
          setMode(m)
        } else if (st?.found) {
          toast.warn('Escolha o modo', `A ${key} existe no Jira mas ainda não tem rascunho. Selecione Negócio ou Técnico para importar.`)
          return
        } else {
          toast.warn('Issue não encontrada', `Não achei a ${key} no Jira nem rascunho salvo na base.`)
          return
        }
      }

      if (draftRes) {
        const externallyEdited =
          stateRes?.found && stateRes.descriptionHash && draftRes.trackerDescriptionHash
          && stateRes.descriptionHash !== draftRes.trackerDescriptionHash

        if (externallyEdited) {
          const useJira = await confirm({
            title: 'Descrição alterada no Jira',
            tone: 'warn',
            message: (
              <>A descrição da <b>{key}</b> foi alterada <b>direto no Jira</b> depois da última sincronização
                deste rascunho. O que deseja usar como base?</>
            ),
            confirmLabel: 'Usar o Jira',
            cancelLabel: 'Continuar rascunho',
          })
          restoreDraft(draftRes)
          if (useJira) {
            const next: TurnMessage[] = [
              ...draftRes.conversation.map((msg) => ({ role: msg.role as 'po' | 'assistant', content: msg.content })),
              { role: 'po' as const, content: `/ISSUE ${key}` },
            ]
            setMessages(next)
            turn.mutate({ conversation: next, mode: m!, artifact })
            toast.info('Reimportando do Jira', 'Atualizando o contexto com a versão mais recente da issue…')
          } else {
            toast.success('Rascunho retomado', resumeDetail(draftRes))
          }
        } else {
          restoreDraft(draftRes)
          toast.success('Rascunho retomado', resumeDetail(draftRes))
        }
        return
      }

      if (stateRes?.found) {
        setBoundIssue({ key, summary: stateRes.summary ?? undefined })
        const next: TurnMessage[] = [{ role: 'po' as const, content: `/ISSUE ${key}` }]
        setMessages(next)
        scrollDown()
        turn.mutate({ conversation: next, mode: m!, artifact })
        toast.info('Importando do Jira', `${key} — ${stateRes.summary ?? ''}`)
        return
      }

      setBoundIssue({ key })
      toast.warn('Issue não encontrada', `Não achei a ${key} no Jira (ou o tracker está sem acesso). A chave ficou vinculada e você pode especificar do zero.`)
    } finally {
      setLookupBusy(false)
    }
  }

  const pendingCount = (artifact.match(/\[PENDENTE/gi) ?? []).length

  const publishDisabledReason = !artifact
    ? 'Nada para publicar ainda'
    : !boundIssue
      ? 'Vincule uma ISSUE do Jira para publicar'
      : certainty < 50
        ? 'A especificação ainda tem muitos pontos de atenção — não é possível publicar no Jira'
        : null

  const publish = async () => {
    if (publishDisabledReason || !mode || publishing) return

    if (certainty < 100) {
      const ok = await confirm({
        title: 'Publicar especificação parcial?',
        tone: 'warn',
        message: (
          <>A especificação da <b>{boundIssue!.key}</b> está em <b>{certainty}% de entendimento da IA</b>
            {pendingCount > 0 && <> com <b>{pendingCount} pendência(s) em aberto</b></>}.
            Não é garantido que a assertividade do desenvolvimento pela IA seja 100%.
            <b> {userName}</b>, está de acordo?</>
        ),
        confirmLabel: 'Sim, publicar',
        cancelLabel: 'Não',
      })
      if (!ok) return
    }

    setPublishing(true)
    try {
      const id = await saveDraft({ conversation: messages, artifact, certainty, ready }, { silent: true })
      if (!id) { toast.error('Falha ao publicar', 'Não consegui salvar o rascunho antes de publicar.'); return }

      const res = await api.post<SpecPublishOutcome>(`/api/spec-assistant/refinements/${id}/publish`, { acceptPartial: true })
      setVersion(res.data.version ?? version)
      setPublished(true)
      setPublications((p) => [...p, {
        version: res.data.version ?? version,
        publishedAt: new Date().toISOString(),
        publishedByName: userName,
        certainty,
        pendingCount: res.data.pendingCount,
      }])
      setTrackerUrl(res.data.trackerUrl)
      refreshSidebar()
      toast.success(`Publicada v${res.data.version} no Jira`, `Descrição da ${boundIssue!.key} atualizada (${certainty}% · ${res.data.pendingCount} pendência(s)).`)
    } catch (e: unknown) {
      const err = e as { response?: { data?: { message?: string } } }
      toast.error('Falha ao publicar', err.response?.data?.message ?? 'Erro inesperado ao publicar no Jira.')
    } finally {
      setPublishing(false)
    }
  }

  const reset = () => {
    setMode(null); setMessages([]); setArtifact(''); setCertainty(0); setReady(false)
    setBoundIssue(null); setIssueKeyInput(''); setRefinementId(null); setVersion('0.0.0')
    setPublished(false); setPublications([]); setTrackerUrl(null); setSavedAt(null); setActiveFile(0); setSources([])
    setCliSession(null)
  }

  const copyArtifact = async (all = false) => {
    try {
      await navigator.clipboard.writeText(all || files.length === 1 ? artifact : current.content)
      setCopied(true)
      setTimeout(() => setCopied(false), 2200)
    } catch { /* clipboard bloqueado */ }
  }

  const mc = mode ? MODES[mode] : null
  const files = splitArtifactFiles(artifact, mc?.file ?? 'especificacao.md')
  const current = files[Math.min(activeFile, files.length - 1)]

  const revisionHistoryMd = buildRevisionHistoryMd(publications)
  const showRevisionHistory = !!revisionHistoryMd && !!artifact
    && (mode !== 'tecnico' || current.name.toLowerCase().includes('progress'))

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Especificação</li>
          <li>Refinamento</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">
            Refinamento
            <span className="spec-ia-tag"><i className="fa-solid fa-wand-magic-sparkles"></i>IA</span>
          </h1>
        </div>
      </div>

      <div className="spec-split">
        <aside className="spec-side">
          <div className="spec-side-search">
            <PoInput
              className="form-input mono"
              placeholder="DRHOPERACAO-230"
              value={issueKeyInput}
              onChange={(e) => setIssueKeyInput(e.target.value)}
              onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); void lookupIssue() } }}
            />
            <PoButton
              className="btn-mini brand sm"
              onClick={() => void lookupIssue()}
              disabled={lookupBusy || turn.isPending}
              title="Buscar a ISSUE (rascunho salvo ou Jira)"
            >
              {lookupBusy ? <i className="fa-solid fa-circle-notch fa-spin"></i> : <i className="fa-solid fa-magnifying-glass"></i>}
            </PoButton>
          </div>
          <hr className="spec-side-hr" />
          <div className="spec-side-groups">
            {sidebarQuery.isLoading && <div className="spec-side-empty"><i className="fa-solid fa-circle-notch fa-spin"></i> Carregando…</div>}
            {!sidebarQuery.isLoading && (sidebarQuery.data?.length ?? 0) === 0 && (
              <div className="spec-side-empty">Nenhum refinamento da sua equipe ainda.</div>
            )}
            {groupSidebar(buildIssueRows(sidebarQuery.data ?? [])).map((g) => (
              <div key={g.label} className="spec-side-group">
                <div className="spec-side-group-t" title={g.hint}>{g.label}</div>
                {g.rows.map((row) => {
                  const st = rowStatus(row)
                  const modes = [row.negocio, row.tecnico].filter((m): m is SpecSidebarItemDto => !!m)
                  const isActiveRow = modes.some((m) => m.id === refinementId)
                  const target = modes.filter((m) => m.isActive).sort((a, b) => b.updatedAt.localeCompare(a.updatedAt))[0] ?? modes[0]
                  return (
                    <div
                      key={row.key}
                      role="button"
                      tabIndex={0}
                      className={`spec-side-item${isActiveRow ? ' active' : ''}`}
                      onClick={() => target && void openRefinement(target)}
                      onKeyDown={(e) => { if (e.key === 'Enter' && target) void openRefinement(target) }}
                      title={`${st.label}${row.sprintName ? ` · ${row.sprintName}` : ''}${row.authorName ? ` · por ${row.authorName}` : ''}`}
                    >
                      <i className={`fa-solid ${st.icon}`} style={{ color: st.color }}></i>
                      <span className="k">{row.issueKey ?? '(sem ISSUE)'}</span>
                      {authorInitials(row.authorName) && (
                        <span className="a" title={`Refinado por ${row.authorName}`}>
                          {authorInitials(row.authorName)}
                        </span>
                      )}
                      {row.negocio && (
                        <span
                          className={`m ${chipClass(row.negocio)}`}
                          title={chipTitle(row.negocio)}
                          onClick={(e) => { e.stopPropagation(); void openRefinement(row.negocio!) }}
                        >N</span>
                      )}
                      {row.tecnico && (
                        <span
                          className={`m ${chipClass(row.tecnico)}`}
                          title={chipTitle(row.tecnico)}
                          onClick={(e) => { e.stopPropagation(); void openRefinement(row.tecnico!) }}
                        >T</span>
                      )}
                    </div>
                  )
                })}
              </div>
            ))}
          </div>
        </aside>

        <div className="spec-chat">
          {mode && (
            <div className="spec-active-mode" style={{ '--mc': mc!.color } as React.CSSProperties}>
              <span>
                <i className={`fa-solid ${mc!.icon}`}></i> {mc!.label}
                {boundIssue && (
                  <span className="spec-issue-chip" title={boundIssue.summary}>
                    <i className="fa-brands fa-jira"></i> {boundIssue.key}
                  </span>
                )}
              </span>
              <PoButton onClick={reset}><i className="fa-solid fa-rotate-left"></i> Trocar modo / recomeçar</PoButton>
            </div>
          )}

          <div className="spec-chat-scroll" ref={scrollRef}>
            {!mode && (
              <div className="spec-hero">
                <div className="spec-hero-ic"><i className="fa-solid fa-wand-magic-sparkles"></i></div>
                <h2>Vamos especificar juntos?</h2>
                <p>
                  Escolha o modo. A IA vai <b>entrevistar você</b> — analisando cada resposta com o conhecimento
                  do produto — e só encerra quando tiver <b>100% de certeza</b> de que entendeu 100% da atividade.
                  O documento vai sendo montado ao lado, em tempo real.
                </p>
                <div className="spec-modes">
                  {(Object.keys(MODES) as Mode[]).map((k) => {
                    const m = MODES[k]
                    return (
                      <PoButton key={k} className="spec-mode-card" style={{ '--mc': m.color } as React.CSSProperties} onClick={() => setMode(k)}>
                        <div className="spec-mode-ic"><i className={`fa-solid ${m.icon}`}></i></div>
                        <div className="spec-mode-tag">{m.tag}</div>
                        <div className="spec-mode-label">{m.label}</div>
                        <div className="spec-mode-desc">{m.desc}</div>
                        <div className="spec-mode-go">Começar <i className="fa-solid fa-arrow-right"></i></div>
                      </PoButton>
                    )
                  })}
                </div>
              </div>
            )}

            {mode && messages.length === 0 && (
              <div className="spec-hero mode-chosen">
                <div className="spec-mode-banner" style={{ '--mc': mc!.color } as React.CSSProperties}>
                  <div className="spec-mode-ic sm" style={{ '--mc': mc!.color } as React.CSSProperties}>
                    <i className={`fa-solid ${mc!.icon}`}></i>
                  </div>
                  <div className="spec-mode-banner-t">
                    <b>{mc!.label}</b>
                    <span>Já existe uma ISSUE no Jira? Busque a chave na barra lateral — eu retomo o rascunho salvo ou importo tudo do Jira. Ou comece do zero digitando abaixo.</span>
                  </div>
                </div>

                <div className="spec-mode-quick-label">Exemplos para começar</div>
                <div className="spec-mode-quick">
                  {mc!.quicks.map((q) => (
                    <PoButton key={q} className="spec-quick" onClick={() => send(q)}>{q}</PoButton>
                  ))}
                </div>
              </div>
            )}

            {messages.length > 0 && (
              <div className="spec-msgs">
                {messages.map((m, i) => (
                  <div key={i} className={`spec-msg ${m.role === 'po' ? 'user' : 'bot'}`}>
                    <span className={`spec-ava ${m.role === 'po' ? 'you' : 'bot'}`}>
                      {m.role === 'po' ? 'PO' : <i className="fa-solid fa-wand-magic-sparkles"></i>}
                    </span>
                    <div
                      className="spec-bubble"
                      {...(m.role === 'assistant'
                        ? { dangerouslySetInnerHTML: { __html: renderMarkdownBody(normalizeChatMarkdown(m.content)) } }
                        : { children: m.content })}
                    />
                  </div>
                ))}
                {turn.isPending && (
                  <div className="spec-msg bot">
                    <span className="spec-ava bot"><i className="fa-solid fa-wand-magic-sparkles"></i></span>
                    <div className="spec-bubble">
                      <div className="spec-typing"><span></span><span></span><span></span></div>
                    </div>
                  </div>
                )}
              </div>
            )}
          </div>

          {mode && (
            <>
              <form className="spec-composer" onSubmit={(e) => { e.preventDefault(); send() }}>
                <PoTextarea
                  rows={2}
                  placeholder={messages.length === 0
                    ? 'Descreva a atividade ou use /ISSUE DRHXXXX-123 para importar do Jira… (Enter envia)'
                    : 'Responda as perguntas… (/ISSUE chave importa do Jira · Enter envia)'}
                  value={input}
                  onChange={(e) => setInput(e.target.value)}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); send() }
                  }}
                />
                <PoButton type="submit" className="spec-send" disabled={turn.isPending || !input.trim()} title="Enviar">
                  {turn.isPending ? <i className="fa-solid fa-circle-notch fa-spin"></i> : <i className="fa-solid fa-paper-plane"></i>}
                </PoButton>
              </form>
              <div className="spec-disclaimer">
                <i className="fa-solid fa-shield-halved"></i>
                A IA usa a base de conhecimento do produto e não inventa comportamento do sistema — quando não sabe, pergunta.
              </div>
              {sources.length > 0 && (
                <details className="spec-sources">
                  <summary className="spec-sources-h">
                    <i className="fa-solid fa-book-open"></i>
                    <span>Fontes consultadas neste turno ({sources.length})</span>
                    <i className="fa-solid fa-chevron-down chev"></i>
                  </summary>
                  <ul className="spec-sources-list">
                    {sources.map((s, i) => (
                      <li key={`${s.source}-${i}`} title={s.source}>
                        <span className="spec-source-lane">{s.lane}</span>
                        <span className="spec-source-title">{s.title}</span>
                      </li>
                    ))}
                  </ul>
                </details>
              )}
            </>
          )}
        </div>

        <div className="spec-artifact-pane">
          <div className="spec-art-head">
            {mode === 'tecnico' && files.length > 1 && artifact ? (
              <PoTabs className="spec-file-tabs">
                {files.map((f, i) => (
                  <PoButton
                    key={f.name}
                    className={`spec-file-tab${i === Math.min(activeFile, files.length - 1) ? ' active' : ''}`}
                    onClick={() => setActiveFile(i)}
                  >
                    <i className="fa-solid fa-file-lines"></i> {f.name}
                  </PoButton>
                ))}
              </PoTabs>
            ) : mode === 'tecnico' ? (
              <span className="spec-art-file">
                <i className="fa-solid fa-file-lines"></i>
                {artifact ? current.name : mc!.file}
              </span>
            ) : (
              <span className="spec-art-file">
                <i className="fa-solid fa-file-lines"></i>
                Especificação
              </span>
            )}
            {artifact && <span className="spec-art-live"><i className="fa-solid fa-circle"></i>ao vivo</span>}
            <div className="u-row u-items-center u-gap-6" style={{ marginLeft: 'auto' }}>
              {published && (
                trackerUrl ? (
                  <a
                    className="spec-version-chip is-link"
                    href={trackerUrl}
                    target="_blank"
                    rel="noopener noreferrer"
                    title={`Abrir ${boundIssue?.key ?? 'a issue publicada'} no tracker (${trackerUrl})`}
                  >
                    <i className="fa-solid fa-arrow-up-right-from-square"></i> v{version}
                  </a>
                ) : (
                  <span className="spec-version-chip" title="Publicada — link da issue indisponível">v{version}</span>
                )
              )}
              <PoButton className="btn-mini ghost sm" disabled={!artifact} onClick={() => copyArtifact(false)}
                title={files.length > 1 ? `Copiar ${current.name}` : 'Copiar documento'}>
                <i className={`fa-solid ${copied ? 'fa-check' : 'fa-copy'}`}></i> {copied ? 'Copiado' : 'Copiar'}
              </PoButton>
              <PoButton
                className="btn-mini ghost sm"
                disabled={!artifact || !mode}
                onClick={() => void saveDraft({ conversation: messages, artifact, certainty, ready })}
                title={savedAt ? `Último salvamento: ${savedAt.toLocaleTimeString('pt-BR')}` : 'Salvar rascunho na base'}
              >
                <i className="fa-solid fa-floppy-disk"></i> Salvar
              </PoButton>
              <span title={publishDisabledReason ?? 'Atualiza a descrição da issue no Jira (wiki markup)'}>
                <PoButton
                  className="btn-mini brand sm"
                  disabled={!!publishDisabledReason || publishing}
                  onClick={() => void publish()}
                >
                  {publishing
                    ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Publicando…</>
                    : <><i className="fa-brands fa-jira"></i> Publicar</>}
                </PoButton>
              </span>
            </div>
          </div>

          <div className={`spec-art${artifact ? '' : ' empty'}`}>
            {!artifact ? (
              <div className="spec-art-empty">
                <i className="fa-solid fa-file-circle-question"></i>
                {mode === 'tecnico'
                  ? 'O pacote SDD (spec, plan, tasks e progress) aparece aqui e evolui a cada resposta.'
                  : 'O documento aparece aqui e evolui a cada resposta sua na entrevista.'}
              </div>
            ) : (
              <div className="spec-art-body">
                <div className="spec-md" dangerouslySetInnerHTML={{ __html: renderMarkdownBody(current.content) }} />
                {showRevisionHistory && (
                  <div
                    className="spec-md spec-revision-history"
                    title="Gerado pelo sistema a cada publicação — mesma versão do chip"
                    dangerouslySetInnerHTML={{ __html: renderMarkdownBody(revisionHistoryMd) }}
                  />
                )}
              </div>
            )}
          </div>

          <div className="spec-cert">
            <span>Certeza da IA</span>
            <div className="kb-bar">
              <span style={{
                width: `${Math.max(2, certainty)}%`,
                background: certainty >= 80 ? 'var(--st-done)' : certainty >= 50 ? 'var(--st-retry)' : 'var(--st-failed)',
                display: 'block', height: '100%', borderRadius: 4,
              }} />
            </div>
            <b>{certainty}%</b>
            <label className="spec-autosave" title="Salva o rascunho automaticamente a cada turno">
              <div className={`switch${autosave ? ' on' : ''}`} onClick={() => setAutosave((v) => !v)} role="switch" aria-checked={autosave}>
                <div className="knob" />
              </div>
              autosave
            </label>
            {ready && <span className="spec-art-live"><i className="fa-solid fa-circle-check"></i> pronto para publicar</span>}
          </div>
        </div>
      </div>
    </div>
  )
}
