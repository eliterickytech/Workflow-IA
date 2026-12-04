import { PoBreadcrumb, PoButton, PoInput, PoCheckbox, PoBadge } from '../../components/po/Controls'
import { PoTable } from '../../components/po/Table'
import { PoTextField } from '../../components/po/Field'
import { useMemo, useState } from 'react'
import { Panel } from '../../components/widgets/Widgets'
import { BackButton } from '../../components/widgets/BackButton'
import { useToast } from '../../components/feedback/Feedback'
import {
  useDeleteProductDatabase,
  useProductDatabases,
  useProductDatabaseTenants,
  useTestProductDatabase,
  useUpsertProductDatabase,
} from '../../hooks/useProductDatabases'
import type { ProductDatabaseEnvironmentDto } from '../../hooks/useProductDatabases'
import { apiErrorMessage } from '../../lib/api'
import { useAuth } from '../../lib/auth'

interface Props {
  onBack: () => void
}

interface Draft {
  environment: string
  displayName: string
  connectionString: string
  controlDatabase: string
  reviewTenant: string
  isActive: boolean
  isNew: boolean
}

const EMPTY: Draft = {
  environment: '',
  displayName: '',
  connectionString: '',
  controlDatabase: 'peoplebudget',
  reviewTenant: '',
  isActive: true,
  isNew: true,
}

const fmtDateTime = (iso: string) => new Date(iso).toLocaleString('pt-BR', {
  day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit',
})

/**
 * Bancos do produto por ambiente (dev, hml, prod) do projeto. Cada ambiente vira um servidor MCP
 * de leitura proprio (mongodb-<ambiente>). A credencial e uma so para o projeto, cadastrada pelo
 * admin: entra por aqui e nunca volta para a tela — so o host do cluster.
 */
export function ProductDatabasesSettings({ onBack }: Props) {
  const { isAdmin } = useAuth()
  const toast = useToast()
  const { data, isLoading, isError } = useProductDatabases()
  const upsert = useUpsertProductDatabase()
  const remove = useDeleteProductDatabase()
  const test = useTestProductDatabase()

  const [draft, setDraft] = useState<Draft | null>(null)
  const [confirmRemove, setConfirmRemove] = useState<string | null>(null)
  const [tenantsOf, setTenantsOf] = useState<string | null>(null)
  const [refreshToken, setRefreshToken] = useState(0)
  const [search, setSearch] = useState('')
  const tenants = useProductDatabaseTenants(tenantsOf, refreshToken)

  const environments = data ?? []

  const filteredTenants = useMemo(() => {
    const term = search.trim().toLowerCase()
    return (tenants.data ?? []).filter((t) => !term
      || t.clientName.toLowerCase().includes(term)
      || (t.smallName ?? '').toLowerCase().includes(term)
      || t.database.toLowerCase().includes(term))
  }, [tenants.data, search])

  const edit = (e: ProductDatabaseEnvironmentDto) => setDraft({
    environment: e.environment,
    displayName: e.displayName ?? '',
    connectionString: '',
    controlDatabase: e.controlDatabase,
    reviewTenant: e.reviewTenant ?? '',
    isActive: e.isActive,
    isNew: false,
  })

  const handleSave = async () => {
    if (!draft) return
    try {
      await upsert.mutateAsync({
        environment: draft.environment,
        displayName: draft.displayName || null,
        connectionString: draft.connectionString || null,
        controlDatabase: draft.controlDatabase || null,
        reviewTenant: draft.reviewTenant,
        isActive: draft.isActive,
      })
      toast.success('Ambiente salvo', `O servidor MCP mongodb-${draft.environment.trim().toLowerCase()} está pronto. Rode a Sincronização para levá-lo às ferramentas de IA.`)
      setDraft(null)
    } catch (e) {
      toast.error('Falha ao salvar', apiErrorMessage(e))
    }
  }

  const handleTest = async (environment: string) => {
    try {
      const r = await test.mutateAsync(environment)
      if (r.ok) toast.success('Conexão ok', r.message)
      else toast.error('Conexão falhou', r.message)
    } catch (e) {
      toast.error('Conexão falhou', apiErrorMessage(e))
    }
  }

  const handleRemove = async (environment: string) => {
    try {
      await remove.mutateAsync(environment)
      toast.success('Ambiente removido', `O servidor MCP mongodb-${environment} foi desativado.`)
      if (tenantsOf === environment) setTenantsOf(null)
    } catch (e) {
      toast.error('Falha ao remover', apiErrorMessage(e))
    } finally {
      setConfirmRemove(null)
    }
  }

  return (
    <div>
      <div className="page-head">
        <PoBreadcrumb className="crumb">
          <li>PeopleBudget</li>
          <li>Sistema</li>
          <li className="u-pointer" onClick={onBack}>Configuração de sistema</li>
          <li>Bancos do produto</li>
        </PoBreadcrumb>
        <div className="page-head-row">
          <h1 className="page-h1">Bancos do produto</h1>
          <div className="u-ml-auto u-row u-items-center u-gap-10">
            <BackButton label="Voltar" />
            {isAdmin && !draft && (
              <PoButton type="button" className="btn-mini brand" onClick={() => setDraft({ ...EMPTY })}>
                <i className="fa-solid fa-plus"></i> Novo ambiente
              </PoButton>
            )}
          </div>
        </div>
      </div>

      {draft && (
        <Panel title={draft.isNew ? 'Novo ambiente' : `Ambiente ${draft.environment}`} sub="· uma credencial do banco para todo o projeto">
          <div className="u-col u-gap-14">
            <div className="u-row u-gap-14" style={{ flexWrap: 'wrap' }}>
              <div className="u-col u-gap-4" style={{ width: 180 }}>
                <label className="form-label">Ambiente</label>
                <PoInput
                  className="form-input mono"
                  list="product-db-envs"
                  placeholder="dev, hml ou prod"
                  value={draft.environment}
                  disabled={!draft.isNew}
                  onChange={(e) => setDraft({ ...draft, environment: e.target.value })}
                />
                <datalist id="product-db-envs">
                  <option value="dev" />
                  <option value="hml" />
                  <option value="prod" />
                </datalist>
              </div>
              <div className="u-col u-gap-4" style={{ width: 260 }}>
                <label className="form-label">Nome de exibição</label>
                <PoInput
                  className="form-input"
                  placeholder="ex.: Produção"
                  value={draft.displayName}
                  onChange={(e) => setDraft({ ...draft, displayName: e.target.value })}
                />
              </div>
              <div className="u-col u-gap-4" style={{ width: 200 }}>
                <label className="form-label">Banco de controle</label>
                <PoInput
                  className="form-input mono"
                  value={draft.controlDatabase}
                  onChange={(e) => setDraft({ ...draft, controlDatabase: e.target.value })}
                />
              </div>
            </div>

            {draft.environment.trim().toLowerCase() === 'dev' && <PoTextField label="Tenant base da revisão MongoDB (DEV)" value={draft.reviewTenant}
              help="Nome do cliente ou database em DEV. É diferente do banco de controle."
              onChange={(e) => setDraft({ ...draft, reviewTenant: e.target.value })} />}

            <div className="u-col u-gap-4">
              <label className="form-label">Connection string</label>
              <PoInput
                type="password"
                autoComplete="off"
                className="form-input mono"
                placeholder={draft.isNew ? 'mongodb+srv://usuario:senha@cluster...' : 'Cadastrada. Deixe vazio para manter a atual.'}
                value={draft.connectionString}
                onChange={(e) => setDraft({ ...draft, connectionString: e.target.value })}
              />
              <small className="muted u-fs-12">
                Use um usuário do banco só de leitura. A credencial fica cifrada no cadastro do projeto e nunca é exibida de novo.
              </small>
            </div>

            <label className="u-row u-items-center u-gap-8">
              <PoCheckbox
                type="checkbox"
                checked={draft.isActive}
                onChange={(e) => setDraft({ ...draft, isActive: e.target.checked })}
              />
              <span>Ativo (o servidor MCP fica disponível para o projeto)</span>
            </label>

            <div className="u-row u-gap-8">
              <PoButton type="button" className="btn-mini brand" onClick={handleSave} disabled={upsert.isPending || !draft.environment.trim()}>
                {upsert.isPending
                  ? <><i className="fa-solid fa-circle-notch fa-spin"></i> Salvando…</>
                  : <><i className="fa-solid fa-check"></i> Salvar</>}
              </PoButton>
              <PoButton type="button" className="btn-mini ghost" onClick={() => setDraft(null)} disabled={upsert.isPending}>
                Cancelar
              </PoButton>
            </div>
          </div>
        </Panel>
      )}

      <Panel title="Ambientes" sub="· cada ambiente é um servidor MCP de leitura (mongodb-<ambiente>)">
        <div className="table-wrap">
          <PoTable className="rt-table">
            <thead>
              <tr>
                <th>Ambiente</th>
                <th>Servidor MCP</th>
                <th>Cluster</th>
                <th>Banco de controle</th>
                <th>Situação</th>
                <th>Atualizado em</th>
                <th className="ta-r">Ações</th>
              </tr>
            </thead>
            <tbody>
              {isLoading && (
                <tr><td colSpan={7} className="u-empty-cell">Carregando…</td></tr>
              )}
              {isError && (
                <tr><td colSpan={7} className="u-empty-cell u-t-failed">Não foi possível carregar os ambientes. A API está no ar?</td></tr>
              )}
              {!isLoading && !isError && environments.length === 0 && (
                <tr><td colSpan={7} className="u-empty-cell">Nenhum ambiente cadastrado.</td></tr>
              )}
              {environments.map((e) => (
                <tr key={e.environment} className={!e.isActive ? 'row-warn' : undefined}>
                  <td>
                    <strong className="mono">{e.environment}</strong>
                    {e.displayName && <div className="muted u-fs-12">{e.displayName}</div>}
                  </td>
                  <td className="mono">{e.mcpServerName}</td>
                  <td className="mono">{e.connectionHost ?? <span className="muted-2">—</span>}</td>
                  <td className="mono">{e.controlDatabase}</td>
                  <td>
                    <PoBadge className="pill">{e.isActive ? (e.connectionConfigured ? 'ativo' : 'sem credencial') : 'desativado'}</PoBadge>
                  </td>
                  <td>{fmtDateTime(e.updatedAt)}</td>
                  <td className="ta-r">
                    <div className="u-row u-gap-6" style={{ justifyContent: 'flex-end' }}>
                      <PoButton type="button" className="btn-mini ghost" onClick={() => { setTenantsOf(e.environment); setSearch('') }}>
                        <i className="fa-solid fa-building"></i> Tenants
                      </PoButton>
                      {isAdmin && (
                        <>
                          <PoButton type="button" className="btn-mini ghost" onClick={() => handleTest(e.environment)} disabled={test.isPending}>
                            <i className="fa-solid fa-plug"></i> Testar
                          </PoButton>
                          <PoButton type="button" className="btn-mini ghost" onClick={() => edit(e)}>
                            <i className="fa-solid fa-pen"></i> Editar
                          </PoButton>
                          {confirmRemove === e.environment ? (
                            <PoButton type="button" className="btn-mini ghost u-t-failed" onClick={() => handleRemove(e.environment)} disabled={remove.isPending}>
                              <i className="fa-solid fa-triangle-exclamation"></i> Confirmar remoção
                            </PoButton>
                          ) : (
                            <PoButton type="button" className="btn-mini ghost" title="Remover" onClick={() => setConfirmRemove(e.environment)}>
                              <i className="fa-solid fa-trash"></i>
                            </PoButton>
                          )}
                        </>
                      )}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </PoTable>
        </div>
      </Panel>

      {tenantsOf && (
        <Panel
          title={`Tenants · ${tenantsOf}`}
          sub="· mapeamento cliente → database, lido de TenantInformation"
          actions={(
            <div className="u-row u-gap-8 u-items-center">
              <PoInput
                className="form-input"
                style={{ width: 220 }}
                placeholder="Filtrar cliente ou database"
                value={search}
                onChange={(e) => setSearch(e.target.value)}
              />
              <PoButton type="button" className="btn-mini ghost" onClick={() => setRefreshToken((n) => n + 1)} disabled={tenants.isFetching}>
                <i className={`fa-solid fa-rotate${tenants.isFetching ? ' fa-spin' : ''}`}></i> Reler
              </PoButton>
              <PoButton type="button" className="btn-mini ghost" onClick={() => setTenantsOf(null)}>Fechar</PoButton>
            </div>
          )}
        >
          <div className="table-wrap">
            <PoTable className="rt-table">
              <thead>
                <tr>
                  <th>Cliente</th>
                  <th>Nome curto</th>
                  <th>Database</th>
                  <th>Situação</th>
                </tr>
              </thead>
              <tbody>
                {tenants.isLoading && (
                  <tr><td colSpan={4} className="u-empty-cell">Lendo o mapeamento…</td></tr>
                )}
                {tenants.isError && (
                  <tr><td colSpan={4} className="u-empty-cell u-t-failed">{apiErrorMessage(tenants.error, 'Não foi possível ler os tenants.')}</td></tr>
                )}
                {!tenants.isLoading && !tenants.isError && filteredTenants.length === 0 && (
                  <tr><td colSpan={4} className="u-empty-cell">Nenhum tenant encontrado.</td></tr>
                )}
                {filteredTenants.map((t) => (
                  <tr key={t.database} className={!t.isActive ? 'row-warn' : undefined}>
                    <td>{t.clientName}</td>
                    <td>{t.smallName ?? <span className="muted-2">—</span>}</td>
                    <td className="mono">{t.database}</td>
                    <td><PoBadge className="pill">{t.isActive ? 'ativo' : 'inativo'}</PoBadge></td>
                  </tr>
                ))}
              </tbody>
            </PoTable>
          </div>
        </Panel>
      )}
    </div>
  )
}
