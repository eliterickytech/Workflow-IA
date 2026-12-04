import { render, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { BootstrapTemplateDto, PromptTemplateDto } from '../../types/api'
import { PromptTemplatesPage } from './PromptTemplatesPage'

const PROJECT = 'b6008ca7-96ed-4c92-bb4b-8a28c9740d51'

const state = vi.hoisted(() => ({
  isGlobalAdmin: false,
  templates: [] as PromptTemplateDto[],
  bootstrap: undefined as BootstrapTemplateDto[] | undefined,
}))

vi.mock('../../lib/auth', () => ({
  useAuth: () => ({ isGlobalAdmin: state.isGlobalAdmin }),
}))
vi.mock('../../hooks/usePromptTemplates', () => ({
  usePromptTemplates: () => ({ data: state.templates, isFetching: false }),
  useCreatePromptTemplate: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useUpdatePromptTemplate: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useDeletePromptTemplate: () => ({ mutateAsync: vi.fn(), isPending: false }),
}))
vi.mock('../../hooks/useBootstrapDocuments', () => ({
  documentOfTemplate: () => undefined,
  useBootstrapTemplates: (enabled: boolean) => ({ data: enabled ? state.bootstrap : undefined }),
  useMyBootstrapDocuments: () => ({ data: undefined }),
  useUpdateBootstrapTemplate: () => ({ mutateAsync: vi.fn(), isPending: false }),
}))
vi.mock('../../components/feedback/Feedback', () => ({
  useConfirm: () => vi.fn(),
  useToast: () => ({ success: vi.fn(), error: vi.fn() }),
}))

function template(name: string, groupBy: string, projectId: string | null): PromptTemplateDto {
  return {
    id: name,
    name,
    displayName: '',
    content: `# ${name}`,
    version: 'v1',
    description: '',
    groupBy,
    tooltip: '',
    createdBy: '00000000-0000-0000-0000-000000000000',
    updatedBy: null,
    isActive: true,
    createdAt: '2026-10-01T00:00:00Z',
    updatedAt: '2026-10-01T00:00:00Z',
    projectId,
    canEdit: true,
  }
}

const bootstrap: BootstrapTemplateDto = {
  projectId: null,
  fileName: 'AGENTS.md',
  template: '# AGENTS',
  isOverride: false,
  updatedAt: '2026-10-01T00:00:00Z',
  requiredPlaceholders: [],
  forbiddenPlaceholders: ['{{PROJECT_SLUG}}'],
}

const rows = () => document.querySelectorAll('.pt-row')

describe('PromptTemplatesPage', () => {
  beforeEach(() => {
    state.isGlobalAdmin = false
    state.templates = []
    state.bootstrap = [bootstrap]
  })

  it('fora do Admin Global, avisa que o catalogo compartilhado nao aparece', () => {
    state.templates = [
      template('hr-peoplebudget/templates/a.md', 'file-template', PROJECT),
      template('hr-peoplebudget/templates/b.md', 'file-template', PROJECT),
    ]
    render(<PromptTemplatesPage />)

    expect(rows()).toHaveLength(2)
    expect(screen.getByTestId('pt-shared-hidden-note')).toHaveTextContent('Administrador Global')
    expect(screen.queryByRole('group', { name: 'Filtrar por escopo' })).not.toBeInTheDocument()
  })

  it('para o Admin Global, lista todos os modelos devolvidos pela API, sem corte, mais os de bootstrap', () => {
    state.isGlobalAdmin = true
    state.templates = [
      ...Array.from({ length: 115 }, (_, i) => template(`_shared/templates/t${i}.md`, i < 29 ? 'Hooks' : 'file-template', null)),
      ...Array.from({ length: 8 }, (_, i) => template(`hr-peoplebudget/templates/p${i}.md`, 'file-template', PROJECT)),
    ]
    render(<PromptTemplatesPage />)

    expect(rows()).toHaveLength(124)
    expect(screen.getByText(/124 modelos/)).toBeInTheDocument()
    expect(screen.queryByTestId('pt-shared-hidden-note')).not.toBeInTheDocument()
  })

  it('arquivos de mesmo nome em pastas diferentes ganham o papel da pasta no título', () => {
    state.isGlobalAdmin = true
    state.bootstrap = []
    state.templates = [
      template('_shared/templates/spec-assistant/prompt/tecnico.md', 'file-template', null),
      template('_shared/templates/spec-assistant/result/tecnico.md', 'file-template', null),
      template('_shared/templates/spec-assistant/continuation/tecnico.md', 'file-template', null),
      template('_shared/templates/lessons-learned.md', 'file-template', null),
    ]
    render(<PromptTemplatesPage />)

    expect(screen.getByText('tecnico.md — prompt')).toBeInTheDocument()
    expect(screen.getByText('tecnico.md — resultado')).toBeInTheDocument()
    expect(screen.getByText('tecnico.md — continuação')).toBeInTheDocument()
    expect(screen.getByText('lessons-learned.md')).toBeInTheDocument()
  })
})
