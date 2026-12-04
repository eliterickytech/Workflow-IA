import { PoButton } from '../po/Controls'
import { useEffect, useState } from 'react'
import { Outlet } from 'react-router-dom'
import { usePreflightGate, discoverToolPaths } from '../../hooks/usePreflight'
import type { ToolPathItemDto } from '../../types/api'
import { ReadinessContext } from './readiness'

// Modal de descoberta automatica desativado (RIC-169): os caminhos das ferramentas
// agora sao preenchidos MANUALMENTE em Configuracao pessoal > Ambiente. A pendencia
// (resolvedToolPaths vazio) vira notificacao no sino, sem modal bloqueante.
const DISCOVERY_ENABLED = false

/**
 * Gate de configuracao POS-LOGIN (RIC-157). Uma vez autenticado:
 * - Gate 1 (needsPathDiscovery): abre o modal que roda a descoberta de caminhos
 *   (`where`) e persiste no usuario, exibindo o resultado por ferramenta.
 * - Gate 2 (locked): expoe via contexto o estado de trava para o Sidebar e o guard
 *   de rota (todos os menus travados exceto Config Pessoal). Admin/global-admin sao
 *   isentos (o backend ja resolve `exempt`). O status da LLM padrao aparece no
 *   semaforo do header e nas notificacoes do sino (RIC-165), nao mais em banner.
 */
export function ReadinessGate() {
  const gate = usePreflightGate()
  const [discoveryDismissed, setDiscoveryDismissed] = useState(false)

  const locked = gate.data?.locked ?? false
  const needsDiscovery = DISCOVERY_ENABLED && (gate.data?.needsPathDiscovery ?? false) && !discoveryDismissed

  return (
    <ReadinessContext.Provider value={{ locked }}>
      <Outlet />
      {needsDiscovery && (
        <ToolPathDiscoveryModal
          onConfirm={() => {
            setDiscoveryDismissed(true)
            void gate.refetch()
          }}
        />
      )}
    </ReadinessContext.Provider>
  )
}

/** Modal bloqueante que roda a descoberta de caminhos e mostra o resultado por
 * ferramenta. A descoberta e uma unica chamada (POST), entao o modal mostra o loading
 * enquanto roda e a lista consolidada ao terminar; streaming passo-a-passo exigiria um
 * hub dedicado (futuro). */
function ToolPathDiscoveryModal({ onConfirm }: { onConfirm: () => void }) {
  const [items, setItems] = useState<ToolPathItemDto[] | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    let active = true
    discoverToolPaths()
      .then((res) => {
        if (active) setItems(res.items)
      })
      .catch((e) => {
        if (active) setError(e instanceof Error ? e.message : 'Falha na descoberta dos caminhos.')
      })
    return () => {
      active = false
    }
  }, [])

  const running = items === null && error === null

  return (
    <div
      className="modal-scrim"
      style={{ alignItems: 'center', justifyContent: 'center' }}
      role="dialog"
      aria-modal="true"
      aria-label="Configuração do ambiente"
    >
      <div className="pfboot-card" style={{ maxWidth: 520 }} onClick={(e) => e.stopPropagation()}>
        <h1 className="pfboot-title">Configuração do ambiente</h1>
        <p className="pfboot-lede">
          Localizando nesta máquina os caminhos das ferramentas (Node, .NET e as CLIs de IA)
          para que a execução não dependa de configuração manual.
        </p>

        {running && (
          <div className="page-loading" style={{ padding: '24px 0' }}>
            <i className="fa-solid fa-circle-notch fa-spin"></i> &nbsp;Descobrindo caminhos…
          </div>
        )}

        {items && (
          <ul className="pfboot-list">
            {items.map((it) => (
              <li key={it.tool} className="pfboot-item">
                <i
                  className={`fa-solid ${it.found ? 'fa-circle-check u-t-done' : 'fa-circle-xmark u-t-err'}`}
                  aria-hidden="true"
                ></i>
                <span className="pfboot-item-key">{it.tool}</span>
                <span className="pfboot-item-detail">{it.path ?? 'não encontrado'}</span>
              </li>
            ))}
          </ul>
        )}

        {error && <p className="pfboot-err">{error}</p>}

        <PoButton
          type="button"
          className="pfboot-btn"
          onClick={onConfirm}
          disabled={running}
        >
          {running ? 'Descobrindo…' : 'Confirmar'}
        </PoButton>
      </div>
    </div>
  )
}
