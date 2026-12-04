import { PoTable } from '../po/Table'
import { PoButton, PoSelect } from '../po/Controls'
import { useMemo, useState } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { useLlmCliStatus, useLlmProviders } from '../../hooks/useLlmProviders'
import { useUpdateMySettings } from '../../hooks/useUserSettings'
import { useConfirm, useToast } from '../feedback/Feedback'
import { LlmConfigSlider } from './LlmConfigSlider'

/** Visao de uma LLM para a tabela — derivada do snapshot do banco (cli-status). */
export interface LlmRow {
  id: string
  displayName: string
  icon?: string | null
  color?: string | null
  cliTool?: string | null
  cliPrerequisiteKey?: string | null
  cliInstalled: boolean
  authenticated?: boolean | null
  inProfile: boolean
  hasApiToken: boolean
  isDefault: boolean
  preferredChannel?: 'api' | 'cli' | null
}

function errMessage(e: unknown): string {
  const ax = e as { response?: { data?: { message?: string } } }
  return ax?.response?.data?.message || (e instanceof Error ? e.message : 'Falha na operacao.')
}

interface Props {
  projectId?: string
  canEnableProviders?: boolean
  onProviderEnabled?: () => Promise<void>
}

/**
 * Modulo "Provedores LLM": grid de 5 colunas (provedor | instalado | autenticado |
 * padrao | acoes). CARREGA do banco (cli-status) — o probe da CLI so roda na 1a vez
 * (snapshot vazio) ou no re-teste do slider; a tela NAO sonda a cada abertura.
 * Configurar abre o slider unico; Excluir (desabilitado na padrao) remove a ref do
 * perfil apos confirmacao.
 */
export function LlmProvidersModule({ projectId, canEnableProviders = false, onProviderEnabled }: Props) {
  const status = useLlmCliStatus(projectId)
  const catalog = useLlmProviders(projectId)
  const update = useUpdateMySettings(projectId)
  const confirm = useConfirm()
  const toast = useToast()
  const qc = useQueryClient()
  const [configuring, setConfiguring] = useState<string | null>(null)
  const [providerToEnable, setProviderToEnable] = useState('')

  const availableProviders = useMemo(() => {
    const granted = new Set((status.data ?? []).map((provider) => provider.providerId))
    return (catalog.data ?? []).filter((provider) => !granted.has(provider.id))
  }, [catalog.data, status.data])

  const rows: LlmRow[] = useMemo(
    () =>
      (status.data ?? []).map((s) => ({
        id: s.providerId,
        displayName: s.displayName,
        icon: s.icon,
        color: s.color,
        cliTool: s.cliTool,
        cliPrerequisiteKey: s.cliPrerequisiteKey,
        cliInstalled: s.installed,
        authenticated: s.authenticated,
        inProfile: true,
        hasApiToken: s.hasApiToken,
        isDefault: s.isDefault,
        preferredChannel: s.preferredChannel,
      })),
    [status.data],
  )

  const refetchAll = () => {
    qc.invalidateQueries({ queryKey: ['llm-cli-status'] })
    qc.invalidateQueries({ queryKey: ['my-settings'] })
    qc.invalidateQueries({ queryKey: ['llm-providers', 'readiness'] })
  }

  const enableProvider = async () => {
    const provider = availableProviders.find((item) => item.id === providerToEnable)
    if (!canEnableProviders || !provider || update.isPending) return
    try {
      await update.mutateAsync({ llmProviders: [{ llmProviderId: provider.id, ensure: true }] })
      setProviderToEnable('')
      setConfiguring(provider.id)
      refetchAll()
      await onProviderEnabled?.()
      toast.success(`${provider.displayName || provider.name} habilitado no seu perfil.`)
    } catch (e) {
      toast.error(errMessage(e))
    }
  }

  const remove = async (row: LlmRow) => {
    if (row.isDefault) return
    const ok = await confirm({
      title: 'Excluir LLM do perfil',
      message: `Remover ${row.displayName} do seu perfil? O token de API e a marcacao de perfil serao removidos. A autenticacao da CLI no host nao e afetada.`,
      confirmLabel: 'Excluir',
      tone: 'danger',
      icon: 'fa-trash',
    })
    if (!ok) return
    try {
      await update.mutateAsync({ llmProviders: [{ llmProviderId: row.id, remove: true }] })
      refetchAll()
      toast.success(`${row.displayName} removida do perfil.`)
    } catch (e) {
      toast.error(errMessage(e))
    }
  }

  const current = rows.find((r) => r.id === configuring) ?? null

  return (
    <div className="pset-card">
      <div className="pset-card-top">
        <i className="fa-solid fa-microchip"></i> <b>Provedores LLM</b>
        <span className="llmt-hint">1 padrao ativo</span>
      </div>
      <div className="pset-card-body">
        {canEnableProviders && !status.isLoading && !status.isError && availableProviders.length > 0 && (
          <form className="llmt-enable" aria-label="Habilitar provedor LLM" onSubmit={(event) => { event.preventDefault(); void enableProvider() }}>
            <label>
              <span>Adicionar provedor ao meu perfil</span>
              <PoSelect className="form-input" aria-label="Provedor LLM para habilitar" value={providerToEnable} onChange={(event) => setProviderToEnable(event.target.value)} disabled={update.isPending}>
                <option value="">Selecione um provedor</option>
                {availableProviders.map((provider) => <option key={provider.id} value={provider.id}>{provider.displayName || provider.name}</option>)}
              </PoSelect>
            </label>
            <PoButton type="submit" className="btn-mini brand" disabled={!providerToEnable || update.isPending} loading={update.isPending}>
              Habilitar provedor
            </PoButton>
          </form>
        )}
        <div className="llmt-wrap">
          <PoTable className="llmt">
            <thead>
              <tr>
                <th>Provedor</th>
                <th className="ta-c">Instalado</th>
                <th className="ta-c">Autenticado</th>
                <th className="ta-c">Padrao</th>
                <th className="ta-c">Canal de geracao</th>
                <th className="ta-r">Acoes</th>
              </tr>
            </thead>
            <tbody>
              {rows.map((r) => (
                <LlmRowView key={r.id} row={r} onConfigure={() => setConfiguring(r.id)} onDelete={() => remove(r)} />
              ))}
              {rows.length === 0 && (
                <tr>
                  <td colSpan={6} className="u-empty-cell">
                    {status.isLoading ? 'Carregando provedores...' : status.isError ? 'Nao foi possivel carregar os provedores habilitados.' : 'Nenhum provedor LLM habilitado no seu perfil.'}
                  </td>
                </tr>
              )}
            </tbody>
          </PoTable>
        </div>
        {!canEnableProviders && <p className="llmc-hint">Para adicionar outro provedor LLM ao seu perfil, solicite a liberacao a um administrador.</p>}
      </div>

      {current && (
        <LlmConfigSlider
          row={current}
          projectId={projectId}
          onClose={() => setConfiguring(null)}
          onChanged={refetchAll}
        />
      )}
    </div>
  )
}

/** Bolinha verde (Sim) / vermelha (Nao) com rotulo. `null` = nao verificavel. */
function StatusDot({ value, title }: { value: boolean | null | undefined; title?: string }) {
  const state = value === true ? 'yes' : value === false ? 'no' : 'unknown'
  const label = value === true ? 'Sim' : value === false ? 'Nao' : 'N/D'
  return (
    <span className={`llmt-dot ${state}`} title={title}>
      <span className="d"></span>
      {label}
    </span>
  )
}

function LlmRowView({ row, onConfigure, onDelete }: { row: LlmRow; onConfigure: () => void; onDelete: () => void }) {
  return (
    <tr>
      <td>
        <div className="llmt-prov">
          {(row.icon ?? '').trim().startsWith('<svg') ? (
            <span className="llmt-av" style={{ background: '#fff' }} dangerouslySetInnerHTML={{ __html: row.icon! }} />
          ) : (
            <span className="llmt-av" style={{ background: row.color ?? '#8b5cf6' }}>
              <i className={row.icon ?? 'fa-solid fa-microchip'}></i>
            </span>
          )}
          <div className="llmt-name">
            <b>{row.displayName}</b>
            {row.cliTool && <small>{row.cliTool}</small>}
          </div>
        </div>
      </td>
      <td className="ta-c">
        <StatusDot value={row.cliInstalled} />
      </td>
      <td className="ta-c">
        <StatusDot
          value={row.authenticated}
          title={row.authenticated === null || row.authenticated === undefined ? 'Nao verificavel a partir do host' : undefined}
        />
      </td>
      <td className="ta-c">
        <span className={`llmt-def ${row.isDefault ? 'yes' : 'no'}`}>{row.isDefault ? 'Sim' : 'Nao'}</span>
      </td>
      <td className="ta-r">
        <span className="llmt-hint">{row.preferredChannel === 'api' ? 'API key' : row.preferredChannel === 'cli' ? 'CLI' : 'Automatico'}</span>
      </td>
      <td className="ta-r">
        <div className="llmt-acts">
          <PoButton type="button" className="llmt-ic" title="Configurar" onClick={onConfigure}>
            <i className="fa-solid fa-gear"></i>
          </PoButton>
          <PoButton
            type="button"
            className="llmt-ic danger"
            title={row.isDefault ? 'Defina outro padrao antes de excluir' : 'Excluir do perfil'}
            disabled={row.isDefault}
            onClick={onDelete}
          >
            <i className="fa-solid fa-trash"></i>
          </PoButton>
        </div>
      </td>
    </tr>
  )
}
