import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'

/** Ambiente do banco do produto. A connection string nunca vem da API: só se está cadastrada e o host. */
export interface ProductDatabaseEnvironmentDto {
  environment: string
  displayName?: string | null
  connectionConfigured: boolean
  connectionHost?: string | null
  controlDatabase: string
  reviewTenant?: string | null
  isActive: boolean
  mcpServerName: string
  updatedAt: string
}

export interface UpsertProductDatabasePayload {
  environment: string
  displayName?: string | null
  /** Vazio mantém a credencial atual; obrigatória só na criação. */
  connectionString?: string | null
  controlDatabase?: string | null
  reviewTenant?: string | null
  isActive: boolean
}

export interface ProductDatabaseTenantDto {
  clientName: string
  smallName?: string | null
  database: string
  isActive: boolean
}

export interface ProductDatabaseTestDto {
  ok: boolean
  message: string
  tenantCount: number
}

const KEY = ['product-databases']

/** Bancos do produto por ambiente do projeto (project_settings.productDatabases). */
export function useProductDatabases() {
  return useQuery({
    queryKey: KEY,
    queryFn: async () => (await api.get<ProductDatabaseEnvironmentDto[]>('/api/admin/product-databases')).data,
    staleTime: 60_000,
  })
}

export function useUpsertProductDatabase() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (payload: UpsertProductDatabasePayload) =>
      (await api.put<ProductDatabaseEnvironmentDto>('/api/admin/product-databases', payload)).data,
    onSuccess: () => { qc.invalidateQueries({ queryKey: KEY }) },
  })
}

export function useDeleteProductDatabase() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: async (environment: string) => {
      await api.delete(`/api/admin/product-databases/${encodeURIComponent(environment)}`)
    },
    onSuccess: () => { qc.invalidateQueries({ queryKey: KEY }) },
  })
}

export function useTestProductDatabase() {
  return useMutation({
    mutationFn: async (environment: string) =>
      (await api.post<ProductDatabaseTestDto>(`/api/admin/product-databases/${encodeURIComponent(environment)}/test`)).data,
  })
}

/** Tenants do ambiente, lidos de TenantInformation pela credencial cadastrada. */
export function useProductDatabaseTenants(environment: string | null, refreshToken = 0) {
  return useQuery({
    queryKey: [...KEY, 'tenants', environment, refreshToken],
    enabled: !!environment,
    queryFn: async () =>
      (await api.get<ProductDatabaseTenantDto[]>(
        `/api/admin/product-databases/${encodeURIComponent(environment!)}/tenants`,
        { params: refreshToken > 0 ? { refresh: true } : undefined },
      )).data,
    staleTime: 5 * 60_000,
    retry: false,
  })
}
