import { PoBreadcrumb, PoBadge, PoButton } from '../../components/po/Controls'
import { useMemo } from 'react'
import type { CSSProperties } from 'react'
import { useLocation, useNavigate, useSearchParams } from 'react-router-dom'
import { KpiCard, Panel, StatCard } from '../../components/widgets/Widgets'
import { Sparkline } from '../../components/charts/Charts'
import { useEstimationRule, unitLabel } from '../../hooks/useEstimationRule'
import { useRoiSettings } from '../../hooks/useRoiSettings'
import { useProductDatabases } from '../../hooks/useProductDatabases'
import { useHookStats } from '../../hooks/useHookStats'
import { useSyncState } from '../../hooks/useEnvironmentSync'
import { isSettled } from '../../lib/syncStatus'
import { EstimationRuleSettings } from './EstimationRuleSettings'
import { RoiSettings } from './RoiSettings'
import { ProductDatabasesSettings } from './ProductDatabasesSettings'
import { HooksPanel } from './HooksPanel'
import { ACTIVE_HOOKS } from './hookCatalog'

// Permite chaves de CSS custom properties (--x) em inline styles.
type CSSVars = CSSProperties & Record<`--${string}`, string>

type SubSection = 'estimation-rule' | 'roi' | 'hooks' | 'product-databases'
const SUB_SECTIONS: readonly SubSection[] = ['estimation-rule', 'roi', 'hooks', 'product-databases']

/** Janela da telemetria de hooks no resumo: a mesma do padrao do HooksPanel (cache compartilhado). */
const HOOK_DAYS = 30

/**
 * Hub de "Configuracao de sistema" (global): ROI, regra de estimativa, sincronizacao,
 * efetividade dos hooks e os itens ainda em construcao. Abre no hub de cards; a secao
 * aberta vai na URL (?secao=roi) para o "Voltar" padrao (history back) e o voltar do
 * navegador retornarem ao hub, e para a secao poder ser aberta por link.
 * A configuracao PESSOAL (ambiente do usuario) vive em /settings/personal, fora daqui.
 */
export function SettingsPage() {
  const navigate = useNavigate()
  const location = useLocation()
  const [params, setParams] = useSearchParams()
  const raw = params.get('secao')
  const section = SUB_SECTIONS.find((s) => s === raw) ?? 'home'

  const open = (s: SubSection) => setParams({ secao: s }, { state: { fromHub: true } })
  // Veio do hub: desempilha (o voltar do navegador nao repete a secao). Veio por link: troca a entrada.
  const goHome = () => {
    if ((location.state as { fromHub?: boolean } | null)?.fromHub) navigate(-1)
    else setParams({}, { replace: true })
  }

  if (section === 'roi') return <RoiSettings onBack={goHome} />
  if (section === 'estimation-rule') return <EstimationRuleSettings onBack={goHome} />
  if (section === 'hooks') return <HooksPanel onBack={goHome} />
  if (section === 'product-databases') return <ProductDatabasesSettings onBack={goHome} />

  return <SettingsHome onOpen={open} onSync={() => navigate('/sync')} />
}

// ── Hub ──────────────────────────────────────────────────────────────────────

type Tone = 'ok' | 'warn' | 'fail' | 'info' | 'muted'

const TONE_COLOR: Record<Tone, string> = {
  ok: 'var(--st-done)',
  warn: 'var(--st-retry)',
  fail: 'var(--st-failed)',
  info: 'var(--tt-primary)',
  muted: 'var(--fg3)',
}

interface CardStatus { label: string; tone: Tone; icon?: string }

const fmtDateTime = (iso?: string | null) => (iso ? new Date(iso).toLocaleString('pt-BR', {
  day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit',
}) : null)

const fmtUsd = (v: number) =>
  v.toLocaleString('pt-BR', { style: 'currency', currency: 'USD', maximumFractionDigits: 2 })

const plural = (n: number, one: string, many: string) => `${n} ${n === 1 ? one : many}`

const UNIT_TITLE: Record<string, string> = { points: 'Pontos', hours: 'Horas', days: 'Dias' }

/** Itens em construcao: aparecem no hub, sem destino ainda. */
const SOON_ITEMS = [
  {
    icon: 'fa-microchip',
    color: 'var(--wf-middle)',
    title: 'Provedores LLM',
    description: 'Endpoints, modelos disponíveis e catálogo de provedores. As chaves de API são pessoais (cadastradas na configuração pessoal).',
  },
  {
    icon: 'fa-shield-halved',
    color: 'var(--st-failed)',
    title: 'Política de senhas',
    description: 'Tamanho mínimo, complexidade, bloqueio por tentativas e tempo de sessão JWT.',
  },
  {
    icon: 'fa-palette',
    color: 'var(--st-retry)',
    title: 'Marca e tema',
    description: 'Cor primária, logo, densidade visual padrão para novos usuários.',
  },
]

const READY_COUNT = 4

function SettingsHome({ onOpen, onSync }: { onOpen: (s: SubSection) => void; onSync: () => void }) {
  const estimation = useEstimationRule()
  const roi = useRoiSettings()
  const productDbs = useProductDatabases()
  const hooks = useHookStats(HOOK_DAYS)
  const sync = useSyncState(true)

  const fetching = estimation.isFetching || roi.isFetching || hooks.isFetching || sync.isFetching

  // ── Regra de estimativa
  const est = estimation.data
  const estValue = est ? (UNIT_TITLE[est.unit] ?? unitLabel(est.unit)) : null
  const estPreview = !est ? null
    : est.unit === 'hours' ? `1 ponto = ${est.hoursPerPoint} h`
      : est.unit === 'days' ? `1 ponto = ${plural(est.daysPerPoint, 'dia', 'dias')}`
        : 'Fibonacci, sem conversão para tempo'

  // ── ROI
  const roiData = roi.data
  const baselineCount = roiData ? Object.keys(roiData.manualHoursPerWorkflow ?? {}).length : 0

  // ── Hooks (mesmo agregado do HooksPanel com o grupo "Todos")
  const hookTotals = useMemo(() => {
    const list = hooks.data?.hooks ?? []
    const fired = new Set(list.filter((h) => h.fires > 0).map((h) => h.hookName))
    const daily = new Array<number>(HOOK_DAYS).fill(0)
    list.forEach((h) => (h.daily ?? []).forEach((c, i) => { if (i < HOOK_DAYS) daily[i] += c }))
    return {
      fires: list.reduce((s, h) => s + h.fires, 0),
      blocks: list.reduce((s, h) => s + h.blocks, 0),
      warns: list.reduce((s, h) => s + h.warns, 0),
      never: ACTIVE_HOOKS.filter((n) => !fired.has(n)).length,
      daily,
    }
  }, [hooks.data])

  // ── Sincronizacao do ambiente
  const syncTotals = useMemo(() => {
    const processes = sync.data?.processes ?? []
    return {
      total: processes.length,
      done: processes.filter((p) => isSettled(p.status)).length,
      failed: processes.filter((p) => p.status === 'Failed').length,
      updatedAt: sync.data?.updatedAt ?? null,
    }
  }, [sync.data])

  const syncStatus: CardStatus | undefined = sync.isError
    ? { label: 'indisponível', tone: 'muted', icon: 'fa-plug-circle-xmark' }
    : !sync.data ? undefined
      : syncTotals.failed > 0 ? { label: `${plural(syncTotals.failed, 'grupo', 'grupos')} com falha`, tone: 'fail', icon: 'fa-xmark' }
        : syncTotals.total === 0 ? { label: 'nunca sincronizado', tone: 'warn', icon: 'fa-circle-exclamation' }
          : syncTotals.done === syncTotals.total ? { label: 'em dia', tone: 'ok', icon: 'fa-check' }
            : { label: `${syncTotals.done} de ${syncTotals.total} grupos`, tone: 'warn', icon: 'fa-clock' }

  const hookStatus: CardStatus | undefined = hooks.isError
    ? { label: 'indisponível', tone: 'muted', icon: 'fa-plug-circle-xmark' }
    : !hooks.data ? undefined
      : hookTotals.blocks > 0 ? { label: plural(hookTotals.blocks, 'bloqueio', 'bloqueios'), tone: 'fail', icon: 'fa-ban' }
        : hookTotals.warns > 0 ? { label: plural(hookTotals.warns, 'aviso', 'avisos'), tone: 'warn', icon: 'fa-triangle-exclamation' }
          : hookTotals.fires > 0 ? { label: 'sem bloqueios', tone: 'ok', icon: 'fa-check' }
            : { label: 'sem disparos', tone: 'muted', icon: 'fa-moon' }

  const estStatus: CardStatus | undefined = estimation.isError
    ? { label: 'indisponível', tone: 'muted', icon: 'fa-plug-circle-xmark' }
    : est ? { label: `em ${unitLabel(est.unit)}`, tone: 'info', icon: 'fa-ruler' } : undefined

  const roiStatus: CardStatus | undefined = roi.isError
    ? { label: 'indisponível', tone: 'muted', icon: 'fa-plug-circle-xmark' }
    : !roiData ? undefined
      : roiData.hourlyRateUsd > 0 ? { label: `${fmtUsd(roiData.hourlyRateUsd)}/h`, tone: 'ok', icon: 'fa-check' }
        : { label: 'custo-hora não definido', tone: 'warn', icon: 'fa-circle-exclamation' }

  const activeDbs = (productDbs.data ?? []).filter((e) => e.isActive && e.connectionConfigured)
  const productDbStatus: CardStatus | undefined = productDbs.isError
    ? { label: 'indisponível', tone: 'muted', icon: 'fa-plug-circle-xmark' }
    : !productDbs.data ? undefined
      : activeDbs.length > 0 ? { label: plural(activeDbs.length, 'ambiente', 'ambientes'), tone: 'ok', icon: 'fa-check' }
        : { label: 'nenhum ambiente', tone: 'warn', icon: 'fa-circle-exclamation' }

  const dash = <span className="muted-2">—</span>

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Sistema</li>
          <li>Configuração de sistema</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Configuração de sistema</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <div className="page-head-meta">
              {fetching
                ? <><i className="fa-solid fa-circle-notch fa-spin"></i>&nbsp;atualizando…</>
                : <>{READY_COUNT} disponíveis · {SOON_ITEMS.length} em breve</>}
            </div>
          </div>
        </div>
      </div>

      <div className="kpi-row act-summary">
        <KpiCard icon="fa-rotate" className="brand kpi-hero">
          <div className="stat-kicker">Sincronização do ambiente</div>
          <div className="stat-value u-fs-40">
            {sync.data && syncTotals.total > 0 ? `${syncTotals.done}/${syncTotals.total}` : '—'}
          </div>
          <div className="stat-delta">
            {sync.isError ? 'estado indisponível'
              : !sync.data ? 'carregando…'
                : syncTotals.total === 0 ? 'nenhuma sincronização nesta conta'
                  : syncTotals.failed > 0 ? `${plural(syncTotals.failed, 'grupo', 'grupos')} com falha`
                    : `grupos em dia${syncTotals.updatedAt ? ` · ${fmtDateTime(syncTotals.updatedAt)}` : ''}`}
          </div>
        </KpiCard>

        <StatCard
          kicker={`Disparos de hooks · ${HOOK_DAYS}d`}
          value={hooks.data ? String(hookTotals.fires) : dash}
          sub={hooks.data
            ? `${plural(hookTotals.blocks, 'bloqueio', 'bloqueios')} · ${plural(hookTotals.never, 'nunca disparou', 'nunca dispararam')}`
            : hooks.isError ? 'telemetria indisponível' : 'carregando…'}
          icon="fa-heart-pulse"
          iconColor="var(--st-done)"
        >
          {hookTotals.fires > 0 && (
            <div className="kpi-spark sm">
              <Sparkline data={hookTotals.daily} color="var(--st-done)" w={130} h={28} />
            </div>
          )}
        </StatCard>

        <StatCard
          kicker="Regra de estimativa"
          value={estValue ?? dash}
          sub={estPreview ?? (estimation.isError ? 'regra indisponível' : 'carregando…')}
          icon="fa-ruler-combined"
          iconColor="var(--wf-middle)"
        />

        <StatCard
          kicker="Custo-hora (ROI)"
          value={roiData ? fmtUsd(roiData.hourlyRateUsd) : dash}
          sub={roiData
            ? `${plural(baselineCount, 'workflow', 'workflows')} com baseline manual`
            : roi.isError ? 'configuração indisponível' : 'carregando…'}
          icon="fa-coins"
          iconColor="var(--st-retry)"
        />
      </div>

      <div className="settings-groups">
        <Panel
          title={<><i className="fa-solid fa-sliders settings-group-ic"></i>Projeto e indicadores</>}
          sub="· regras do cadastro de atividades e dos relatórios"
          actions={<PoBadge className="pill">3 itens</PoBadge>}
        >
          <div className="settings-list">
            <SettingsCard
              icon="fa-ruler-combined"
              color="var(--wf-middle)"
              title="Regra de estimativa"
              description="Define o que o story point significa: pontos puros (Fibonacci), horas ou dias. Usado no cadastro de atividades e nos relatórios."
              status={estStatus}
              meta={est ? `${estPreview} · atualizado em ${fmtDateTime(est.updatedAt)}` : undefined}
              onClick={() => onOpen('estimation-rule')}
            />
            <SettingsCard
              icon="fa-coins"
              color="var(--st-retry)"
              title="Configurações de ROI"
              description="Custo-hora de desenvolvimento, baseline de horas manuais por workflow e parâmetros do indicador de ROI no painel executivo."
              status={roiStatus}
              meta={roiData
                ? `${plural(baselineCount, 'workflow', 'workflows')} com baseline · atualizado em ${fmtDateTime(roiData.updatedAt)}`
                : undefined}
              onClick={() => onOpen('roi')}
            />
            <SettingsCard
              icon="fa-database"
              color="var(--st-done)"
              title="Bancos do produto"
              description="Credencial do MongoDB do produto por ambiente (dev, hml, prod). Cada ambiente vira um MCP de leitura (mongodb-<ambiente>) com o mapeamento de tenants por cliente."
              status={productDbStatus}
              meta={activeDbs.length > 0 ? activeDbs.map((e) => e.mcpServerName).join(' · ') : undefined}
              onClick={() => onOpen('product-databases')}
            />
          </div>
        </Panel>

        <Panel
          title={<><i className="fa-solid fa-terminal settings-group-ic"></i>Ambiente e harness</>}
          sub="· arquivos das ferramentas de IA e telemetria"
          actions={<PoBadge className="pill">2 itens</PoBadge>}
        >
          <div className="settings-list">
            <SettingsCard
              icon="fa-rotate"
              color="var(--tt-primary)"
              title="Sincronização"
              description="Sincronização do ambiente e do catálogo: projeta o conhecimento do banco para os arquivos que as suas ferramentas de IA leem (AGENTS.md, wrappers, skills, MCP) e alinha as divergências entre .ai/ e o banco."
              status={syncStatus}
              meta={sync.data && syncTotals.total > 0
                ? `${syncTotals.done} de ${syncTotals.total} grupos concluídos${syncTotals.updatedAt ? ` · última em ${fmtDateTime(syncTotals.updatedAt)}` : ''}`
                : undefined}
              onClick={onSync}
            />
            <SettingsCard
              icon="fa-heart-pulse"
              color="var(--st-done)"
              title="Efetividade dos hooks"
              description="Telemetria dos hooks do harness: disparos, avisos, bloqueios, duração média e último disparo por hook (últimos 30 dias). Mostra quem nunca dispara (candidato a remoção)."
              status={hookStatus}
              meta={hooks.data
                ? `${plural(hookTotals.fires, 'disparo', 'disparos')} em ${HOOK_DAYS} dias · ${plural(hookTotals.never, 'hook sem disparo', 'hooks sem disparo')}`
                : undefined}
              onClick={() => onOpen('hooks')}
            />
          </div>
        </Panel>
      </div>

      <Panel
        title={<><i className="fa-solid fa-hammer settings-group-ic"></i>Em breve</>}
        sub="· itens de configuração em construção"
        actions={<PoBadge className="pill">{plural(SOON_ITEMS.length, 'item', 'itens')}</PoBadge>}
      >
        <div className="settings-grid">
          {SOON_ITEMS.map((item) => (
            <SettingsCard key={item.title} {...item} soon />
          ))}
        </div>
      </Panel>
    </div>
  )
}

interface SettingsCardProps {
  icon: string
  /** Cor de destaque (variavel do tema): faixa lateral, icone e hover. */
  color: string
  title: string
  description: string
  status?: CardStatus
  /** Linha de fatos do item (valor atual, ultima atualizacao). */
  meta?: string
  soon?: boolean
  onClick?: () => void
}

function SettingsCard({ icon, color, title, description, status, meta, soon, onClick }: SettingsCardProps) {
  const style: CSSVars = { '--sc': color }
  return (
    <PoButton
      type="button"
      className={`settings-card${soon ? ' is-soon' : ''}`}
      style={style}
      onClick={soon ? undefined : onClick}
      disabled={soon}
      title={soon ? 'Em construção' : 'Abrir configuração'}
    >
      <span className="settings-card-icon">
        <i className={`fa-solid ${icon}`}></i>
      </span>
      <span className="settings-card-body">
        <span className="settings-card-title">
          <b>{title}</b>
          {soon && (
            <span className="settings-card-status" style={{ '--stc': TONE_COLOR.muted } as CSSVars}>
              <i className="fa-solid fa-hammer"></i> em breve
            </span>
          )}
          {!soon && status && (
            <span className="settings-card-status" style={{ '--stc': TONE_COLOR[status.tone] } as CSSVars}>
              {status.icon && <i className={`fa-solid ${status.icon}`}></i>} {status.label}
            </span>
          )}
        </span>
        <small>{description}</small>
        {meta && <span className="settings-card-meta">{meta}</span>}
      </span>
      {!soon && (
        <span className="settings-card-go" aria-hidden="true">
          <i className="fa-solid fa-arrow-right"></i>
        </span>
      )}
    </PoButton>
  )
}
