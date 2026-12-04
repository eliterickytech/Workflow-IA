import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { DbScriptDto, DbScriptRunDto } from '../../types/api'
import { DbScriptsPage } from './DbScriptsPage'

const state = vi.hoisted(() => ({
  scripts: [] as DbScriptDto[],
  runs: [] as DbScriptRunDto[],
  tenants: vi.fn(),
  start: vi.fn(),
  confirm: vi.fn(),
}))

vi.mock('../../hooks/useDbScripts', () => ({
  useDbScripts: () => ({ data: state.scripts, isFetching: false }),
  useDbScriptVersions: () => ({ data: [], isLoading: false }),
  useSaveDbScript: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useDeactivateDbScript: () => ({ mutate: vi.fn(), isPending: false }),
  useDbScriptTenants: (environment: string, enabled?: boolean) => {
    state.tenants(environment, enabled)
    return { data: [{ client: 'Cliente X', smallName: 'CLX', database: 'tenant_x' }], isLoading: false, isError: false }
  },
  useDbScriptRuns: () => ({ data: state.runs, isLoading: false }),
  useDbScriptRunsRealtime: () => undefined,
  useStartDbScriptRun: () => ({ mutateAsync: state.start, isPending: false }),
  useCancelDbScriptRun: () => ({ mutate: vi.fn(), isPending: false }),
  downloadDbScriptFile: vi.fn(),
}))
vi.mock('../../components/feedback/Feedback', () => ({
  useConfirm: () => state.confirm,
  useToast: () => ({ success: vi.fn(), error: vi.fn() }),
}))

function script(patch: Partial<DbScriptDto>): DbScriptDto {
  return {
    id: 'id-1', projectId: 'p', key: 'data-fix.excluir-curva', name: 'Excluir curva', description: '', category: 'DataFix',
    version: 2, isActive: true, capabilities: ['write'], environments: ['dev', 'prod'],
    parameters: [{ name: 'SimulationManagementId', type: 'guid', required: true, label: 'Simulação', description: null }],
    steps: [{ id: 'excluir', kind: 'deleteMany', collection: 'X', pipeline: null, filter: '{"_id":{"$param":"SimulationManagementId"}}', update: null, columns: null }],
    legacySource: null, createdBy: 'u', createdAt: '2026-10-01T00:00:00Z', updatedBy: null,
    updatedAt: '2026-10-01T00:00:00Z', writes: true, ...patch,
  }
}

function run(patch: Partial<DbScriptRunDto>): DbScriptRunDto {
  return {
    id: 'run-1', projectId: 'p', scriptId: 'id-1', scriptKey: 'data-fix.excluir-curva', scriptVersion: 2, environment: 'dev',
    tenant: 'CLX', tenantDatabase: 'tenant_x', parameters: { SimulationManagementId: '"5DA286AB-C278-4CB1-A37A-03380D375D47"' },
    mode: 'dryRun', dryRunId: null, issue: null, outputDirectory: 'C:\\Extracoes', status: 'succeeded',
    progress: { percent: 100, processed: 12, total: 12, stepId: null },
    files: [{ stepId: 'divergentes', path: 'C:\\Extracoes\\backup.csv', rows: 12, role: 'backup' }],
    writeResults: [{ stepId: 'excluir', kind: 'deleteMany', matched: 12, modified: 0, deleted: 0, simulated: true }],
    requestedBy: 'u', origin: 'portal', host: 'h', createdAt: '2026-10-22T10:00:00Z', startedAt: null, finishedAt: null, error: null,
    ...patch,
  }
}

const legacy = () => script({ id: 'id-2', key: 'others.legado', name: 'Legado', isActive: false, writes: false, category: 'Others',
  capabilities: ['read', 'extraction'], parameters: [], steps: [], legacySource: 'db.getCollection("X").find()' })

function openRun(name: string) {
  const row = screen.getByText(name).closest('tr')!
  fireEvent.click(within(row).getByTitle('Executar'))
}

describe('DbScriptsPage', () => {
  beforeEach(() => {
    state.scripts = []
    state.runs = []
    state.tenants.mockClear()
    state.start.mockReset()
    state.confirm.mockReset().mockResolvedValue(true)
  })

  it('nao executa extracao Datadog sem tenant configurado', () => {
    state.scripts = [script({ name: 'RUM sem tenant', writes: false, environments: ['prod'], parameters: [],
      steps: [{ id: 'views', kind: 'datadogRumViews', collection: 'rum', pipeline: '{}', filter: null, update: null, columns: [] }] })]
    render(<DbScriptsPage />)
    openRun('RUM sem tenant')
    expect(screen.getByRole('button', { name: /Extrair CSV/ })).toBeDisabled()
    expect(screen.getByText('MCP Datadog · Tenant não configurado')).toBeInTheDocument()
  })

  it('mostra o periodo efetivamente consultado sem esconder o fim solicitado', () => {
    state.scripts = [script({})]
    state.runs = [run({ mode: 'extract', writeResults: [],
      parameters: { To: '"2026-11-04T23:59:59Z"' },
      readWindow: { from: '2026-10-05T00:00:00Z', to: '2026-11-04T21:16:47Z' } })]
    render(<DbScriptsPage />)
    openRun('Excluir curva')
    expect(screen.getByText(/Período consultado \(Brasília\):/)).toHaveTextContent('04/11/2026, 18:16:47')
    expect(screen.getByText(/Período consultado \(Brasília\):/)).toHaveTextContent('acessos posteriores ficam para a próxima consulta')
    expect(screen.getByText(/To="2026-11-04T23:59:59Z"/)).toBeInTheDocument()
  })

  it('executa a extracao Datadog pelo Portal sem pedir tenant ou conexao MongoDB', async () => {
    state.scripts = [script({ name: 'Acessos TRHO', key: 'datadog.relatorio-acessos-trho', category: 'Datadog',
      writes: false, capabilities: ['read', 'extraction'], environments: ['prod'], parameters: [
        { name: 'From', type: 'date', required: true, label: 'Inicio', description: null },
        { name: 'To', type: 'date', required: true, label: 'Fim', description: null },
      ], steps: [{ id: 'views', kind: 'datadogRumViews', collection: 'rum', pipeline: '{"tenantId":"tenant-ficticio","tenantName":"TOTVS"}', filter: null, update: null, columns: [] }] })]
    render(<DbScriptsPage />)
    openRun('Acessos TRHO')
    expect(state.tenants).toHaveBeenCalledWith('prod', false)
    expect(screen.queryByText('Tenant (cliente)')).not.toBeInTheDocument()
    expect(screen.getByText('MCP Datadog · Tenant TOTVS')).toBeInTheDocument()
    expect(screen.queryByText(/todos os tenants/)).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Extrair CSV/ })).toBeDisabled()
    fireEvent.change(within(screen.getByText('Inicio').closest('.fld')!).getByRole('textbox'), { target: { value: '2026-11-01T00:00:00-03:00' } })
    fireEvent.change(within(screen.getByText('Fim').closest('.fld')!).getByRole('textbox'), { target: { value: '2026-11-02T00:00:00-03:00' } })
    fireEvent.change(screen.getByPlaceholderText('RIC-123'), { target: { value: 'DRHOPERACAO-1183' } })
    fireEvent.click(screen.getByRole('button', { name: /Extrair CSV/ }))
    await waitFor(() => expect(state.start).toHaveBeenCalledWith(expect.objectContaining({
      script: 'datadog.relatorio-acessos-trho', environment: 'prod', tenant: '', mode: 'extract', issue: 'DRHOPERACAO-1183',
    })))
  })

  it('lista em tabela com situacao e acao de executar so para os ativos', () => {
    state.scripts = [script({}), legacy()]
    render(<DbScriptsPage />)

    expect(screen.getByText('2 registros · 1 ativo')).toBeInTheDocument()
    expect(screen.getAllByText('Aguardando conversão').length).toBeGreaterThan(0)
    const legacyRow = screen.getByText('Legado').closest('tr')!
    expect(within(legacyRow).getByTitle('Converta e ative para executar')).toBeDisabled()
  })

  it('escrita comeca por dry-run e cobra o parametro obrigatorio e a pasta sem ISSUE', () => {
    state.scripts = [script({})]
    render(<DbScriptsPage />)
    openRun('Excluir curva')

    expect(screen.getByRole('button', { name: /Rodar dry-run/ })).toBeDisabled()
    expect(screen.getByText('SimulationManagementId')).toBeInTheDocument()
    expect(screen.getByText(/Sem ISSUE, informe a pasta de saída/)).toBeInTheDocument()
  })

  it('dry-run concluido mostra o que seria afetado e oferece o Aplicar', () => {
    state.scripts = [script({})]
    state.runs = [run({})]
    render(<DbScriptsPage />)
    openRun('Excluir curva')

    expect(screen.getByText(/atingiria/)).toHaveTextContent('atingiria 12 documento(s)')
    expect(screen.getByRole('button', { name: /Aplicar/ })).toBeInTheDocument()
    expect(screen.getByRole('progressbar')).toHaveAttribute('aria-valuenow', '100')
  })

  it('dry-run ja aplicado nao oferece o Aplicar de novo', () => {
    state.scripts = [script({})]
    state.runs = [run({ id: 'apply-1', mode: 'apply', dryRunId: 'run-1', status: 'running' }), run({})]
    render(<DbScriptsPage />)
    openRun('Excluir curva')

    expect(screen.queryByRole('button', { name: /Aplicar/ })).not.toBeInTheDocument()
  })

  it('identifica o CSV importado da atividade e permite baixa-lo sem apresentar nova execucao MCP', () => {
    state.scripts = [script({ name: 'Acessos TRHO', writes: false, capabilities: ['read', 'extraction'], parameters: [] })]
    state.runs = [run({ origin: 'activity-artifact', mode: 'extract', issue: 'DRHOPERACAO-1183', writeResults: [], parameters: {} })]
    render(<DbScriptsPage />)
    openRun('Acessos TRHO')
    expect(screen.getByText(/Importado da atividade DRHOPERACAO-1183/)).toBeInTheDocument()
    expect(screen.getByTitle('Baixar')).toBeEnabled()
  })

  it('passos mostram a fonte legada ao lado para a conversao', () => {
    state.scripts = [legacy()]
    render(<DbScriptsPage />)
    fireEvent.click(within(screen.getByText('Legado').closest('tr')!).getByTitle('Editar'))
    fireEvent.click(screen.getByRole('button', { name: /Passos/ }))

    expect(screen.getByText('db.getCollection("X").find()')).toBeInTheDocument()
  })
})
