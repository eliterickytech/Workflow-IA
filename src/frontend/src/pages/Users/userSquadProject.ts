import type { ProjectDto, SquadDto } from '../../types/api'

/** Mensagem do backend quando as equipes sao de projetos diferentes. */
export const MIXED_PROJECTS_MESSAGE = 'As equipes selecionadas pertencem a projetos diferentes.'

/** Nome do projeto da equipe; equipe sem projeto e global. */
export function squadProjectName(squad: Pick<SquadDto, 'projectId'>, projects: ProjectDto[] | undefined): string {
  if (!squad.projectId) return 'Global'
  return projects?.find((p) => p.id === squad.projectId)?.name ?? 'Projeto desconhecido'
}

/** Rotulo do seletor: "Projeto · Equipe". */
export function squadLabel(squad: Pick<SquadDto, 'projectId' | 'name'>, projects: ProjectDto[] | undefined): string {
  return `${squadProjectName(squad, projects)} · ${squad.name}`
}

/**
 * Projetos das equipes escolhidas (equipe global nao conta). O vinculo do usuario e gravado no
 * projeto delas: mais de um projeto e recusado.
 */
export function selectedSquadProjects(squadIds: string[], squads: SquadDto[] | undefined): string[] {
  const ids = new Set<string>()
  for (const s of squads ?? []) {
    if (squadIds.includes(s.id) && s.projectId) ids.add(s.projectId)
  }
  return [...ids]
}

/**
 * Projeto que trava o seletor: na edicao, o do cadastro (o vinculo nao muda de projeto); na
 * criacao, o das equipes ja escolhidas. Nulo = qualquer projeto.
 */
export function lockedProjectId(
  editProjectId: string | null | undefined,
  squadIds: string[],
  squads: SquadDto[] | undefined,
): string | null {
  if (editProjectId) return editProjectId
  const projects = selectedSquadProjects(squadIds, squads)
  return projects.length === 1 ? projects[0] : null
}

/** Equipe de outro projeto que o seletor nao deixa marcar (as ja marcadas podem ser desmarcadas). */
export function isSquadBlocked(squad: SquadDto, locked: string | null, selected: boolean): boolean {
  return !selected && !!locked && !!squad.projectId && squad.projectId !== locked
}
