import { PoDialog } from '../../components/po/Dialog'
import { PoButton } from '../../components/po/Controls'
import type { CatalogFamilyStatus } from '../../hooks/useCatalogSync'

interface Props {
  /** Famílias com divergência, já filtradas (driftCount > 0). */
  families: CatalogFamilyStatus[]
  /** Abre a tela de Sincronização; ao concluir lá, o fluxo volta para cá. */
  onSync: () => void
  /** Segue para a criação da atividade mesmo com arquivos divergentes. */
  onContinue: () => void
  onClose: () => void
}

/**
 * Aviso de arquivos dessincronizados na entrada da criação de atividade.
 * Não bloqueia: o drift típico é de memória (a verdade é o arquivo do disco) e
 * travar a criação por isso pararia o trabalho sem necessidade.
 */
export function SyncPendingModal({ families, onSync, onContinue, onClose }: Props) {
  const total = families.reduce((sum, f) => sum + f.driftCount, 0)

  return (
    <div className="modal-scrim">
      <PoDialog className="modal w-600">
        <div className="modal-head">
          <div>
            <i className="fa-solid fa-triangle-exclamation u-mr-8" style={{ color: 'var(--st-retry)' }}></i>
            <b>Arquivos dessincronizados</b>
          </div>
          <PoButton className="modal-x" onClick={onClose}><i className="fa-solid fa-xmark"></i></PoButton>
        </div>

        <div className="modal-body u-col u-gap-14">
          <p style={{ margin: 0, lineHeight: 1.55 }}>
            Há <b>{total} arquivo{total !== 1 ? 's' : ''}</b> divergente{total !== 1 ? 's' : ''} entre o seu
            disco e o banco. Os agentes desta atividade leem esses arquivos — sincronizar agora garante que
            eles trabalhem com o mesmo conteúdo que todo mundo.
          </p>

          <ul style={{ listStyle: 'none', margin: 0, padding: 0, display: 'flex', flexWrap: 'wrap', gap: 8 }}>
            {families.map((f) => (
              <li key={f.family} className="chip" style={{ fontSize: 11.5 }}>
                {f.family} · <b>{f.driftCount}</b> de {f.totalCount}
              </li>
            ))}
          </ul>

          <p className="muted u-fs-12" style={{ margin: 0, lineHeight: 1.5 }}>
            Ao sincronizar você vai para a tela de Sincronização do ambiente; o botão <b>Continuar</b> de lá
            traz você de volta para a criação da atividade.
          </p>
        </div>

        <div className="modal-foot">
          <PoButton type="button" className="btn-mini ghost" onClick={onContinue}>
            Continuar mesmo assim
          </PoButton>
          <PoButton type="button" className="btn-mini brand" onClick={onSync}>
            <i className="fa-solid fa-rotate-right"></i> Sincronizar agora
          </PoButton>
        </div>
      </PoDialog>
    </div>
  )
}
