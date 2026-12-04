import { PoButton, PoBadge } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { Panel } from '../../components/widgets/Widgets'
import { syncStatusColor, syncStatusIcon, syncStatusLabel } from '../../lib/syncStatus'
import type { SyncProcessDto } from '../../types/api'

export interface LiveProgress {
  status: string
  itemIndex: number
  itemTotal: number
  currentItem?: string | null
  error?: string | null
}

interface Props {
  processes: SyncProcessDto[]
  live: Record<string, LiveProgress>
  statusOf: (p: SyncProcessDto) => string
  busy: boolean
  settled: number
  fails: number
  loading: boolean
  /** Falha ao carregar o estado ou ao rodar a sincronizacao (mensagem pronta). */
  loadError: string | null
  onRun: (key?: string) => void
  onRetry: () => void
}

/**
 * Aba "Ambiente" da tela /sync (RIC-197): cada GRUPO de arquivos que a projecao banco -> disco
 * grava, com o contador assertivo "N de M" (eventos SyncProgress do hub), retry por grupo em
 * falha e o detalhe do erro sob demanda. Desde a RIC-264 nada dispara sozinho: o operador clica
 * em "Sincronizar".
 */
export function EnvironmentSyncSection({
  processes, live, statusOf, busy, settled, fails, loading, loadError, onRun, onRetry,
}: Props) {
  const total = processes.length

  return (
    <>
      {loadError && (
        <div className="modal-warn u-row u-items-center u-gap-10 u-wrap" style={{ marginBottom: 16 }}>
          <i className="fa-solid fa-xmark u-t-failed"></i>
          <span style={{ flex: 1, minWidth: '30ch' }}>
            <b>Não foi possível sincronizar.</b>{' '}
            {loadError} Verifique se a API está atualizada (migrations aplicadas) e tente novamente.
          </span>
          <PoButton type="button" className="btn-mini" onClick={onRetry}>
            <i className="fa-solid fa-rotate-right"></i> Tentar novamente
          </PoButton>
        </div>
      )}

      <Panel
        title="Grupos de arquivos"
        sub={total > 0 ? `· ${settled} de ${total} em dia` : undefined}
        actions={
          <PoButton
            type="button"
            className="btn-mini brand"
            onClick={() => onRun()}
            disabled={busy}
            title="Projetar o banco para os arquivos do seu ambiente"
          >
            <i className={`fa-solid ${busy ? 'fa-circle-notch fa-spin' : 'fa-rotate-right'}`}></i>{' '}
            {busy ? 'Sincronizando…' : 'Sincronizar'}
          </PoButton>
        }
        noBody
      >
        <p className="muted u-fs-13" style={{ margin: 0, padding: '12px 15px 0', maxWidth: '80ch', lineHeight: 1.55 }}>
          Projeta o conhecimento do orquestrador (fonte única no banco) para os arquivos que as suas
          ferramentas de IA leem em disco. Só é gerado o que você tem liberado. Direção única: banco → disco.
        </p>
        {!busy && !loading && !loadError && total > 0 && (
          <div style={{ padding: '12px 15px 0' }}>
            {fails === 0 && settled === total ? (
              <span className="u-t-done u-fs-13">
                <i className="fa-solid fa-circle-check u-mr-8"></i><b>Ambiente sincronizado.</b> Tudo pronto para trabalhar.
              </span>
            ) : (
              <span className={`${fails >= 3 ? 'u-t-failed' : 'u-t-retry'} u-fs-13`}>
                <i className={`fa-solid ${fails >= 3 ? 'fa-xmark' : 'fa-triangle-exclamation'} u-mr-8`}></i>
                <b>Sincronização pendente:</b>{' '}
                {total - settled} {total - settled !== 1 ? 'grupos precisam' : 'grupo precisa'} de sincronização.
              </span>
            )}
          </div>
        )}
        <div className="table-wrap" style={{ marginTop: 12 }}>
          <PoTable className="rt-table">
            <thead>
              <tr>
                <th>Grupo</th>
                <th style={{ width: 220 }}>Arquivos</th>
                <th style={{ width: 150 }}>Situação</th>
              </tr>
            </thead>
            <tbody>
              {processes.map((p) => {
                const st = statusOf(p)
                const progress = live[p.key]
                const showCounter = st === 'Running' && (progress?.itemTotal ?? 0) > 1
                const error = st === 'Running' ? progress?.error : progress?.error ?? p.error
                return (
                    <tr key={p.key} className={st === 'Failed' ? 'row-warn' : undefined} style={{ opacity: st === 'Pending' ? 0.6 : 1 }}>
                      <td>
                        <i className={`fa-solid ${syncStatusIcon(st)} u-mr-8`} style={{ color: syncStatusColor(st) }}></i>
                        <span title={p.toolTip} style={{ fontWeight: 600 }}>{p.displayName}</span>
                      </td>
                      <td className="muted">
                        {showCounter ? (
                          <span>
                            <b>{progress!.itemIndex}</b> de <b>{progress!.itemTotal}</b>
                            {progress?.currentItem ? <> · <span className="mono u-fs-12">{progress.currentItem}</span></> : null}
                          </span>
                        ) : st === 'Running' && progress?.currentItem ? (
                          <span>{progress.currentItem}</span>
                        ) : (
                          `${p.targetPaths.length} ${p.targetPaths.length === 1 ? 'arquivo' : 'arquivos'}`
                        )}
                      </td>
                      <td>
                        <PoBadge className="pill" style={{ color: syncStatusColor(st), background: 'color-mix(in srgb, currentColor 14%, transparent)' }}>
                          {syncStatusLabel(st)}
                        </PoBadge>
                        {error && (
                          <details className="u-mt-6">
                            <summary>Ver detalhe</summary>
                            <code className="mono u-fs-12" style={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>{error}</code>
                          </details>
                        )}
                      </td>
                    </tr>
                )
              })}
              {total === 0 && (
                <tr>
                  <td colSpan={3} className="u-empty-cell">
                    {loadError
                      ? 'Não foi possível carregar os grupos de sincronização.'
                      : loading
                        ? 'Carregando…'
                        : 'Nenhuma sincronização ainda. Clique em Sincronizar para gerar os arquivos do seu ambiente.'}
                  </td>
                </tr>
              )}
            </tbody>
          </PoTable>
        </div>
        <p className="muted u-fs-12" style={{ margin: 0, padding: '10px 15px 14px' }}>
          Diferenças por <code className="mono">contentHash</code> (não por data).
        </p>
      </Panel>
    </>
  )
}
