import { describe, expect, it } from 'vitest'
import type { ProjectDto, SquadDto } from '../../types/api'
import { isSquadBlocked, lockedProjectId, selectedSquadProjects, squadLabel } from './userSquadProject'

const project = (id: string, name: string) => ({ id, name }) as ProjectDto
const squad = (id: string, name: string, projectId: string | null) =>
  ({ id, name, slug: id, projectId, isActive: true, createdAt: '' }) as SquadDto

const projects = [project('p-taf', 'TAF'), project('p-pb', 'HR-PEOPLEBUDGET')]
const taf = squad('s-taf', 'TAF', 'p-taf')
const pb = squad('s-pb', 'Core', 'p-pb')
const global = squad('s-g', 'Plantao', null)
const squads = [taf, pb, global]

describe('userSquadProject', () => {
  it('rotula a equipe com o projeto', () => {
    expect(squadLabel(taf, projects)).toBe('TAF · TAF')
    expect(squadLabel(global, projects)).toBe('Global · Plantao')
  })

  it('deriva o projeto das equipes escolhidas, ignorando as globais', () => {
    expect(selectedSquadProjects(['s-taf', 's-g'], squads)).toEqual(['p-taf'])
    expect(lockedProjectId(null, ['s-taf', 's-g'], squads)).toBe('p-taf')
    expect(lockedProjectId(null, ['s-g'], squads)).toBeNull()
  })

  it('aponta mistura de projetos', () => {
    expect(selectedSquadProjects(['s-taf', 's-pb'], squads)).toHaveLength(2)
    expect(lockedProjectId(null, ['s-taf', 's-pb'], squads)).toBeNull()
  })

  it('na edicao trava no projeto do cadastro e bloqueia equipe de outro projeto', () => {
    const locked = lockedProjectId('p-pb', ['s-pb'], squads)
    expect(locked).toBe('p-pb')
    expect(isSquadBlocked(taf, locked, false)).toBe(true)
    expect(isSquadBlocked(taf, locked, true)).toBe(false)
    expect(isSquadBlocked(global, locked, false)).toBe(false)
    expect(isSquadBlocked(pb, locked, false)).toBe(false)
  })
})
