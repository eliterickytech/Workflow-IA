// Ambiente do backend (ASPNETCORE_ENVIRONMENT) -> rotulo PT + cor (RIC-93). Fonte
// unica de rotulos/cores do badge de ambiente do cabecalho. Cores via variaveis de
// tema (status) para respeitar claro/escuro e a regra de contraste do portal.
// Acentos via \u para nao depender do encoding do arquivo.

export interface EnvInfo {
  label: string
  color: string
}

const ENV_MAP: Record<string, EnvInfo> = {
  development: { label: 'Desenvolvimento', color: 'var(--st-done)' }, // verde
  homolog: { label: 'Homologação', color: 'var(--st-retry)' }, // ambar
  production: { label: 'Produção', color: 'var(--st-failed)' }, // vermelho
}

/** Rotulo + cor do ambiente. Desconhecido -> mostra o nome cru com cor neutra. */
export function envInfo(environment?: string | null): EnvInfo {
  const key = (environment ?? '').trim().toLowerCase()
  return ENV_MAP[key] ?? { label: environment || '—', color: 'var(--fg3)' }
}
