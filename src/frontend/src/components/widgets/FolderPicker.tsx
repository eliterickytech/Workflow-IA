import { PoDialog } from '../po/Dialog'
import { PoButton } from '../po/Controls'
import { useEffect, useState } from 'react'
import { useBrowseDirectories, FS_DRIVES_ROOT } from '../../hooks/useFileSystem'

interface Props {
  open: boolean
  /** Caminho absoluto inicial (opcional). Null = pasta padrao de abertura do backend. */
  initialPath?: string | null
  onClose: () => void
  /** Recebe o caminho ABSOLUTO escolhido (ex.: C:\Projetos\hr-peoplebudget\hr-peoplebudget-ui).
   * O backend aceita tanto absoluto quanto relativo; absoluto e mais claro para o usuario. */
  onSelect: (absolutePath: string) => void
}

/**
 * Modal read-only para navegar diretorios do servidor (backend local) e escolher
 * uma pasta. Navega a maquina inteira: sobe ate a raiz de uma unidade e, dali,
 * ate "Este computador" (lista de unidades) — o repositorio pode estar em qualquer
 * lugar. Retorna o caminho absoluto da pasta escolhida.
 */
export function FolderPicker({ open, initialPath = null, onClose, onSelect }: Props) {
  const [path, setPath] = useState<string | null>(initialPath)
  const { data, isFetching, isError } = useBrowseDirectories(path, open)

  // Reabre sempre a partir do initialPath informado.
  useEffect(() => {
    if (open) setPath(initialPath ?? null)
  }, [open, initialPath])

  if (!open) return null

  const atDrives = data?.path === FS_DRIVES_ROOT
  const currentLabel = atDrives ? 'Este computador' : (data?.path ?? '—')

  return (
    <div className="modal-scrim" onClick={onClose}>
      <PoDialog className="modal w-620" onClick={(e) => e.stopPropagation()}>
        <div className="modal-head">
          <h2 className="page-h1">
            <i className="fa-solid fa-folder-open"></i> Selecionar pasta
          </h2>
          <PoButton type="button" className="modal-x" onClick={onClose}>
            <i className="fa-solid fa-xmark"></i>
          </PoButton>
        </div>

        <div className="modal-body u-col u-gap-10">
          <div className="u-row u-items-center u-gap-8">
            <PoButton
              type="button"
              className="btn-mini ghost"
              disabled={atDrives}
              title="Este computador (unidades)"
              onClick={() => setPath(FS_DRIVES_ROOT)}
            >
              <i className="fa-solid fa-desktop"></i>
            </PoButton>
            <PoButton
              type="button"
              className="btn-mini ghost"
              disabled={!data?.parent || isFetching}
              title="Subir um nível"
              onClick={() => setPath(data?.parent ?? null)}
            >
              <i className="fa-solid fa-arrow-up"></i> Subir
            </PoButton>
            <span className="mono u-fs-12 muted" style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
              {isFetching ? <><i className="fa-solid fa-circle-notch fa-spin"></i> carregando…</> : currentLabel}
            </span>
          </div>

          <div
            className="u-col"
            style={{ maxHeight: 320, overflow: 'auto', border: '1px solid var(--line, rgba(127,127,127,.2))', borderRadius: 8 }}
          >
            {isError && (
              <div className="u-empty-cell u-col u-gap-8">
                <span>Falha ao listar a pasta.</span>
                <PoButton type="button" className="btn-mini ghost" onClick={() => setPath(FS_DRIVES_ROOT)}>
                  <i className="fa-solid fa-desktop"></i> Ir para Este computador
                </PoButton>
              </div>
            )}
            {!isError && (data?.entries.length ?? 0) === 0 && !isFetching && (
              <div className="u-empty-cell">{atDrives ? 'Nenhuma unidade disponível.' : 'Nenhuma subpasta aqui.'}</div>
            )}
            {data?.entries.map((e) => (
              <div key={e.path} className="u-row u-items-center u-gap-8" style={{ padding: '6px 10px' }}>
                <PoButton
                  type="button"
                  className="issue-link u-pointer u-row u-items-center u-gap-6"
                  style={{ background: 'none', border: 'none', flex: 1, textAlign: 'left', minWidth: 0 }}
                  onClick={() => setPath(e.path)}
                  title="Abrir"
                >
                  <i className={`fa-solid ${atDrives ? 'fa-hard-drive' : 'fa-folder'}`}></i>
                  <span style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{e.name}</span>
                </PoButton>
                <PoButton
                  type="button"
                  className="btn-mini ghost xs"
                  title="Usar esta pasta"
                  onClick={() => onSelect(e.path)}
                >
                  <i className="fa-solid fa-check"></i> Usar
                </PoButton>
              </div>
            ))}
          </div>

          {data && !atDrives && (
            <span className="form-hint">
              Pasta atual: <span className="mono">{data.path}</span>
            </span>
          )}
        </div>

        <div className="modal-foot">
          <PoButton type="button" className="btn-mini ghost" onClick={onClose}>Cancelar</PoButton>
          <PoButton
            type="button"
            className="btn-mini brand"
            disabled={!data || atDrives}
            onClick={() => data && !atDrives && onSelect(data.path)}
          >
            <i className="fa-solid fa-check"></i> Selecionar esta pasta
          </PoButton>
        </div>
      </PoDialog>
    </div>
  )
}
