import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { BootstrapDocumentDto, BootstrapTemplateDto } from '../types/api'

export const bootstrapTemplateKey = ['bootstrap-template'] as const

/**
 * Modelos de bootstrap (RIC-280). O AGENTS.md da raiz e generico, igual para todo projeto; o que e
 * do projeto fica no PROJECT.md, renderizado em .ai/<slug>/PROJECT.md.
 */
export const BOOTSTRAP_TEMPLATES = ['AGENTS.md', 'PROJECT.md'] as const
export type BootstrapTemplateName = (typeof BOOTSTRAP_TEMPLATES)[number]

/**
 * Modelos compartilhados dos arquivos de bootstrap (colecao bootstrap_documents, projectId nulo).
 * A API so os entrega ao Administrador Global; `enabled` evita o 403 para os demais perfis. Modelo
 * ausente (migration nao rodou) fica de fora da lista em vez de derrubar os outros.
 */
export function useBootstrapTemplates(enabled = true) {
  return useQuery({
    queryKey: bootstrapTemplateKey,
    queryFn: async () => {
      const results = await Promise.allSettled(
        BOOTSTRAP_TEMPLATES.map(
          async (file) => (await api.get<BootstrapTemplateDto>('/api/bootstrap-documents/template', { params: { file } })).data,
        ),
      )
      return results.flatMap((result) => (result.status === 'fulfilled' ? [result.value] : []))
    },
    staleTime: 30_000,
    retry: false,
    enabled,
  })
}

/** Arquivos de bootstrap renderizados do projeto ativo da sessao (versao + hash). 404 enquanto nenhum foi renderizado. */
export function useMyBootstrapDocuments(enabled = true) {
  return useQuery({
    queryKey: ['bootstrap-document', 'me'],
    queryFn: async () => (await api.get<BootstrapDocumentDto[]>('/api/bootstrap-documents/me')).data,
    staleTime: 30_000,
    retry: false,
    enabled,
  })
}

/** Documento renderizado que um modelo produz: o AGENTS.md na raiz, o PROJECT.md na area do projeto. */
export function documentOfTemplate(documents: BootstrapDocumentDto[] | undefined, file: string) {
  return documents?.find((d) => d.fileName === file || d.fileName.endsWith(`/${file}`))
}

/** Substitui um modelo compartilhado e re-renderiza todos os projetos (nada e escrito em disco). */
export function useUpdateBootstrapTemplate() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async ({ file, template }: { file: string; template: string }) =>
      (await api.put<BootstrapTemplateDto>('/api/bootstrap-documents/template', { projectId: null, file, template })).data,
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: bootstrapTemplateKey })
      qc.invalidateQueries({ queryKey: ['bootstrap-document'] })
      qc.invalidateQueries({ queryKey: ['notifications'] })
    },
  })
}
