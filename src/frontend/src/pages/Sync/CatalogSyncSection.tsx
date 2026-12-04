import { PoButton } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { Panel, Pill } from '../../components/widgets/Widgets'
import {
  DRIFT_KIND_LABEL,
  type CatalogSyncRunResult,
  type CatalogSyncStatus,
} from '../../hooks/useCatalogSync'
import {
  CATALOG_ACTION_COLUMNS,
  CATALOG_ACTION_LABEL,
  CATALOG_MODE_LABEL,
  FAMILY_DIRECTION,
  summarizeCatalogResult,
} from './syncLabels'

interface Props {
  showFamilies?: boolean
  status: CatalogSyncStatus | undefined
  loading: boolean
  /** Algum run do catalogo (apply, simulacao ou prune) em curso. */
  busy: boolean
  result: CatalogSyncRunResult | null
  error: string | null
  onApply: () => void
  onDryRun: () => void
  /** Ausente quando o perfil nao pode remover orfaos (Prune exige Administrador no backend). */
  onPrune?: () => void
}

/**
 * Aba "Catálogo" da tela /sync (RIC-63/RIC-176): familias .ai/ <-> banco com a direcao da verdade
 * de cada uma. "Sincronizar tudo" projeta a verdade (sobrescreve o outro lado); orfaos do lado
 * nao-verdade viram pendencia e so saem com o "Remover órfãos" explicito (Administrador).
 * Antes era a tela /settings/catalog-sync, que repetia metade desta.
 */
export function CatalogSyncSection({ showFamilies = true, status, loading, busy, result, error, onApply, onDryRun, onPrune }: Props) {
  if (showFamilies && loading) {
    return (
      <Panel title="Famílias do catálogo">
        <p className="muted" style={{ margin: 0 }}>Carregando…</p>
      </Panel>
    )
  }

  if (showFamilies && !status?.repoAvailable) {
    return (
      <Panel title="Famílias do catálogo">
        <div className="modal-warn">
          Repositório (<code>.ai/</code>) indisponível no servidor — sincronização em no-op.
        </div>
      </Panel>
    )
  }

  const changed = result?.items.filter((it) => it.action !== 'none') ?? []
  const summary = result ? summarizeCatalogResult(result) : []
  const conflicts = changed.filter((it) => it.action === 'conflict').length

  return (
    <>
      {showFamilies && status && <Panel
        title="Famílias do catálogo"
        sub={`· ${status.families.length} ${status.families.length === 1 ? 'catalogada' : 'catalogadas'}`}
        actions={
          <div className="u-row u-gap-8 u-wrap">
            <PoButton type="button" className="btn-mini brand" disabled={busy} onClick={onApply}>
              <i className={`fa-solid ${busy ? 'fa-circle-notch fa-spin' : 'fa-arrows-rotate'}`}></i>{' '}
              {busy ? 'Sincronizando…' : 'Sincronizar tudo'}
            </PoButton>
            <PoButton type="button" className="btn-mini ghost" disabled={busy} onClick={onDryRun}>
              <i className="fa-solid fa-flask"></i> Simular
            </PoButton>
            {onPrune && (
              <PoButton type="button" className="btn-mini ghost" disabled={busy} onClick={onPrune}>
                <i className="fa-solid fa-broom"></i> Remover órfãos
              </PoButton>
            )}
          </div>
        }
        noBody
      >
        <p className="muted u-fs-13" style={{ margin: 0, padding: '12px 15px', maxWidth: '80ch', lineHeight: 1.55 }}>
          Sincronizar alinha os dois lados de uma vez: o banco reescreve os arquivos que o Portal gera
          (skills, agentes, templates) e os arquivos alimentam o banco no que é escrito em disco
          (licoes aprendidas). Memorias ficam fora da sincronizacao. Item que continuar divergente depois de sincronizar é
          <b> órfão</b>: existe de um lado só. Sincronizar nunca apaga; remover órfãos é decisão
          explícita de um administrador.
        </p>
        {busy && (
          <div role="status" className="muted" style={{ padding: '0 15px 12px' }}>
            <i className="fa-solid fa-circle-notch fa-spin u-mr-8"></i>
            Processando {status.families.length} família(s). Aguarde nesta página até terminar.
          </div>
        )}
        <div className="table-wrap">
          <PoTable className="rt-table">
            <thead>
              <tr>
                <th>Família</th>
                <th>Direção da verdade</th>
                <th style={{ width: 100, textAlign: 'right' }}>Itens</th>
                <th style={{ width: 130, textAlign: 'right' }}>Divergentes</th>
                <th>Situação</th>
              </tr>
            </thead>
            <tbody>
              {status.families.map((f) => (
                <tr key={f.family} className={f.driftCount > 0 ? 'row-warn' : undefined}>
                  <td className="mono u-fs-12">{f.family}</td>
                  <td className="muted">{FAMILY_DIRECTION[f.family] ?? '—'}</td>
                  <td style={{ textAlign: 'right' }}>{f.totalCount}</td>
                  <td style={{ textAlign: 'right' }}>
                    {f.driftCount > 0 ? <Pill color="var(--st-retry)" soft>{f.driftCount}</Pill> : '0'}
                  </td>
                  <td><Pill color={f.driftCount > 0 ? 'var(--st-retry)' : 'var(--st-done)'} soft>
                    {f.driftCount > 0 ? 'Pendente' : 'Sincronizado'}
                  </Pill></td>
                </tr>
              ))}
              {status.families.length === 0 && (
                <tr>
                  <td colSpan={5} className="u-empty-cell">Nenhum item catalogado ainda.</td>
                </tr>
              )}
            </tbody>
          </PoTable>
        </div>
      </Panel>}

      {error && (
        <Panel title="Falha ao sincronizar" headColor="var(--st-failed)">
          <p style={{ margin: 0 }}>{error}</p>
        </Panel>
      )}

      {result && (
        <Panel
          title={`Resultado da ${CATALOG_MODE_LABEL[result.mode] ?? String(result.mode)}`}
          sub={`· ${result.items.length} processado${result.items.length === 1 ? '' : 's'} · ${changed.length} alterado${changed.length === 1 ? '' : 's'}`}
          noBody
        >
          <div className="u-row u-items-center u-gap-8 u-fs-13" style={{ padding: '12px 15px' }} role="status">
            {conflicts > 0 ? (
              <>
                <i className="fa-solid fa-triangle-exclamation" style={{ color: 'var(--st-retry)' }}></i>
                <span>
                  {conflicts} {conflicts === 1 ? 'item ficou' : 'itens ficaram'} em conflito: confira a lista abaixo.
                </span>
              </>
            ) : result.mode === 0 ? (
              <>
                <i className="fa-solid fa-flask" style={{ color: 'var(--st-retry)' }}></i>
                <span>Simulação: {changed.length} itens pendentes. Nenhuma alteração aplicada.</span>
              </>
            ) : changed.length > 0 ? (
              <>
                <i className="fa-solid fa-circle-check" style={{ color: 'var(--st-done)' }}></i>
                <span>{changed.length} {changed.length === 1 ? 'item alinhado' : 'itens alinhados'} entre banco e arquivos.</span>
              </>
            ) : (
              <>
                <i className="fa-solid fa-circle-check" style={{ color: 'var(--st-done)' }}></i>
                <span>Nada a fazer: banco e arquivos já estavam alinhados.</span>
              </>
            )}
          </div>
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Família</th>
                  <th>Direção da verdade</th>
                  {CATALOG_ACTION_COLUMNS.map((c) => (
                    <th key={c.action} className="ta-r" style={{ width: 110 }}>{c.label}</th>
                  ))}
                  <th className="ta-r" style={{ width: 100 }}>Total</th>
                </tr>
              </thead>
              <tbody>
                {summary.map((s) => (
                  <tr key={s.family} className={(s.counts.conflict ?? 0) > 0 ? 'row-warn' : undefined}>
                    <td className="mono u-fs-12">{s.family}</td>
                    <td className="muted">{FAMILY_DIRECTION[s.family] ?? '—'}</td>
                    {CATALOG_ACTION_COLUMNS.map((c) => {
                      const n = s.counts[c.action] ?? 0
                      return (
                        <td key={c.action} className="ta-r">
                          {n === 0
                            ? <span className="muted">0</span>
                            : c.action === 'conflict'
                              ? <Pill color="var(--st-retry)" soft>{n}</Pill>
                              : c.action === 'none' ? n : <b>{n}</b>}
                        </td>
                      )
                    })}
                    <td className="ta-r"><b>{s.total}</b></td>
                  </tr>
                ))}
                {summary.length === 0 && (
                  <tr>
                    <td colSpan={CATALOG_ACTION_COLUMNS.length + 3} className="u-empty-cell">Nenhum item processado.</td>
                  </tr>
                )}
              </tbody>
            </PoTable>
          </div>
        </Panel>
      )}

      {result && changed.length > 0 && (
        <Panel title="Itens alterados" sub={`· ${changed.length}`} noBody>
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Família</th>
                  <th>Item</th>
                  <th style={{ width: 170 }}>Situação</th>
                </tr>
              </thead>
              <tbody>
                {changed.map((it, i) => (
                  <tr key={`${it.family}-${it.key}-${i}`} className={it.action === 'conflict' ? 'row-warn' : undefined}>
                    <td className="mono u-fs-12">{it.family}</td>
                    <td className="mono u-fs-12">{it.key}</td>
                    <td>
                      {it.action === 'conflict'
                        ? <Pill color="var(--st-retry)" soft>Pendente · {DRIFT_KIND_LABEL[it.kind] ?? String(it.kind)}</Pill>
                        : result.mode === 0 ? `Pendente · ${DRIFT_KIND_LABEL[it.kind] ?? String(it.kind)}`
                          : CATALOG_ACTION_LABEL[it.action] ?? it.action}
                    </td>
                  </tr>
                ))}
              </tbody>
            </PoTable>
          </div>
        </Panel>
      )}
    </>
  )
}
