import { PoButton } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { useState } from 'react'
import { Modal } from '../../components/ui/Modal'
import type { KnowledgeValidationDto } from '../../types/api'

type Props = {
  script: string
  validation?: KnowledgeValidationDto | null
  onClose: () => void
}

const WRITE_OPERATIONS = ['Insert', 'Update']

/**
 * "Veja o script" — o script mongosh entregue e a prova de que ele foi conferido
 * (RIC-229).
 *
 * A conferência aparece ANTES do código de propósito. O que decide se o usuário pode
 * descomentar o passo de execução não é a sintaxe do script — é quantos documentos o
 * filtro alcança. Enterrar esse número embaixo do código seria escondê-lo justamente
 * de quem precisa lê-lo antes de rodar.
 */
export function ScriptDetailsModal({ script, validation, onClose }: Props) {
  const [copied, setCopied] = useState(false)

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(script)
      setCopied(true)
      setTimeout(() => setCopied(false), 1600)
    } catch {
      setCopied(false)
    }
  }

  const isWrite = validation ? WRITE_OPERATIONS.includes(validation.operation) : false
  const sample = validation?.sample ?? []
  const columns = sample.length > 0 ? Object.keys(sample[0]) : []

  return (
    <Modal title="Script gerado" icon="fa-file-code" width="w-640" onClose={onClose}>
      {validation && (
        <div className="kqa-modal-db">
          <span className="kqa-modal-db-label">Conferência</span>
          <code>
            {validation.affectedCount != null
              ? `${validation.affectedCount} documento(s) ${isWrite ? 'seriam alterados' : 'retornados'} · ${validation.elapsedMs} ms`
              : `Operação validada · ${validation.elapsedMs} ms`}
          </code>
        </div>
      )}

      <div className="kqa-query">
        <div className="kqa-query-head">
          <span className="kqa-query-outcome">
            <i className="fa-solid fa-shield-halved"></i> Escrita comentada
          </span>
          <PoButton type="button" className="btn-mini" onClick={copy}>
            <i className={`fa-solid ${copied ? 'fa-check' : 'fa-copy'}`}></i>
            {copied ? ' Copiado' : ' Copiar'}
          </PoButton>
        </div>
        <pre className="kqa-query-code">{script}</pre>
      </div>

      {sample.length > 0 && (
        <div className="kqa-query">
          <div className="kqa-query-head">
            <span className="kqa-query-outcome">
              Amostra dos documentos {isWrite ? 'que seriam alterados' : 'retornados'}
            </span>
          </div>
          <div className="kqa-sample-scroll">
            <PoTable className="kqa-sample">
              <thead>
                <tr>
                  {columns.map((column) => (
                    <th key={column}>{column}</th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {sample.map((row, i) => (
                  <tr key={i}>
                    {columns.map((column) => (
                      <td key={column}>{row[column]}</td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </PoTable>
          </div>
        </div>
      )}

      <div className="kqa-modal-foot">
        Cole no Studio 3T. O passo 1 apenas lê; os passos de backup e execução vêm comentados — descomente só depois de
        conferir o que o passo 1 mostrar.
      </div>
    </Modal>
  )
}
