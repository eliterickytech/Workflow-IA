import { useQuery } from '@tanstack/react-query'
import { api } from '../lib/api'
import type { DirectoryListingDto } from '../types/api'

/** Sentinela do backend para a raiz virtual "Este computador" (lista de unidades). */
export const FS_DRIVES_ROOT = '::drives::'

// Navegador de pastas read-only. `path` null => pasta padrao de abertura (backend).
export function useBrowseDirectories(path: string | null, enabled: boolean) {
  return useQuery({
    queryKey: ['fs-browse', path ?? '__root__'],
    queryFn: async () => {
      const params = path ? { path } : undefined
      return (await api.get<DirectoryListingDto>('/api/filesystem/browse', { params })).data
    },
    enabled,
    staleTime: 30_000,
  })
}
