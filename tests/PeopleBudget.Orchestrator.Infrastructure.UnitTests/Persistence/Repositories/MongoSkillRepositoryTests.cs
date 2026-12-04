using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// EXEMPLAR da Fase 4 (repositorios Mongo): teste de INTEGRACAO com mongod real
// via MongoFixture. Prova o round-trip completo (class maps + serializer CSUUID
// de SkillId). Todo repo-test usa [Collection("mongo")] + a MongoFixture.
[Collection("mongo")]
public class MongoSkillRepositoryTests
{
  private readonly MongoSkillRepository _repository;

  public MongoSkillRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<Skill>("skills");
    _repository = new MongoSkillRepository(fixture.Database);
  }

  private static Skill NewSkill(string name = "git")
    => Skill.Create(name, "controla versao", ESkillCategory.VCS, Guid.NewGuid());

  [Fact]
  public async Task AddAsync_ThenGetById_RoundTrips()
  {
    var skill = NewSkill();

    await _repository.AddAsync(skill);
    var found = await _repository.GetByIdAsync(skill.Id);

    Assert.NotNull(found);
    Assert.Equal(skill.Id, found!.Id);
    Assert.Equal("git", found.Name);
    Assert.Equal(ESkillCategory.VCS, found.Category);
  }

  [Fact]
  public async Task GetByIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByIdAsync(SkillId.CreateNew()));
  }

  [Fact]
  public async Task FindAsync_AppliesSpecification()
  {
    var active = NewSkill("a");
    var inactive = NewSkill("b");
    inactive.Deactivate();
    await _repository.AddAsync(active);
    await _repository.AddAsync(inactive);

    var result = await _repository.FindAsync(new ActiveSkillSpecification());

    Assert.Single(result);
    Assert.Equal("a", result[0].Name);
  }

  [Fact]
  public async Task UpdateAsync_PersistsChanges()
  {
    var skill = NewSkill();
    await _repository.AddAsync(skill);

    // Update(name, displayName, description, category, content, isActive):
    // HandlerType saiu; a skill continua ativa apos o update.
    skill.Update("gitlab", null, "nova desc", ESkillCategory.DevOps, null, true);
    await _repository.UpdateAsync(skill);

    var found = await _repository.GetByIdAsync(skill.Id);
    Assert.Equal("gitlab", found!.Name);
    Assert.Equal(ESkillCategory.DevOps, found.Category);
  }

  // RIC-63: proveniencia de sync (CatalogProvenance) faz round-trip completo
  // pelo class map, incluindo o enum Origin como string e o DateTime UTC.
  [Fact]
  public async Task SetProvenance_RoundTrips()
  {
    var skill = NewSkill();
    var syncedAt = new DateTime(2026, 7, 11, 8, 0, 0, DateTimeKind.Utc);
    skill.SetProvenance(new CatalogProvenance(
      ".ai/_shared/skills/git/SKILL.md", "abc123def456", syncedAt, ECatalogOrigin.File));
    await _repository.AddAsync(skill);

    var found = await _repository.GetByIdAsync(skill.Id);

    Assert.NotNull(found!.Provenance);
    Assert.Equal(".ai/_shared/skills/git/SKILL.md", found.Provenance!.SourcePath);
    Assert.Equal("abc123def456", found.Provenance.ContentHash);
    Assert.Equal(syncedAt, found.Provenance.SyncedAt);
    Assert.Equal(ECatalogOrigin.File, found.Provenance.Origin);
  }

  // Doc legado (nunca sincronizado) desserializa com Provenance = null
  // (IgnoreExtraElements + nullable): compatibilidade com o acervo atual.
  [Fact]
  public async Task Provenance_WhenNeverSynced_IsNull()
  {
    var skill = NewSkill();
    await _repository.AddAsync(skill);

    var found = await _repository.GetByIdAsync(skill.Id);

    Assert.Null(found!.Provenance);
  }
}
