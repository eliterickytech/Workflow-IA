// Gera um slug valido para o backend (regex ^[a-z0-9-]+$): minusculas, sem
// acentos, espacos/simbolos viram hifen, sem hifens nas pontas.
export function slugify(input: string): string {
  return input
    .normalize('NFD')
    .replace(/\p{Mn}/gu, '') // remove diacriticos (marcas combinantes)
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
}
