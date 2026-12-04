using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M086_PlanStageChecklist : IMigration
{
  public string Version => "1.85.0";
  public string Name => "Checklist do plan.md compartilhado com criterios de aceite sem tarefas duplicadas";
  public Task UpAsync(IMongoMigrationContext context) => new M085_StageChecklists().UpAsync(context);
  public Task DownAsync(IMongoMigrationContext context) => throw new NotSupportedException("Preservar plano e evidencias.");
}
