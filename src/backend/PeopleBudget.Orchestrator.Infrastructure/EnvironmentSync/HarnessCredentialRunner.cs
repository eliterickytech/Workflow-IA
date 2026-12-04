using PeopleBudget.Orchestrator.Application.Interfaces.Materialization;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

public sealed class HarnessCredentialRunner(IUserRepository users, IHarnessTokenFile tokenFile) : ISyncProcessRunner
{
  public string Key => EnvironmentSyncCatalog.HarnessCredential;

  public async Task<SyncProcessOutcome> RunAsync(SyncContext ctx, CancellationToken ct)
  {
    var user = await users.GetByIdAsync(new UserId(ctx.UserId), ct);
    var membership = user?.MembershipByProject(new ProjectId(ctx.ProjectId));
    if (membership is null)
      return new(ESyncStatus.Skipped, null, [], "Usuario sem vinculo com o projeto ativo.");

    if (membership.ApiTokenProtected is not { Length: > 0 } token)
    {
      await tokenFile.RemoveAsync(ctx.ProjectId, membership.Email, ct);
      return new(ESyncStatus.Skipped, null, [], "Gere o token do harness na Configuracao pessoal.");
    }

    await ctx.ReportAsync(0, 1, "");
    var stored = await tokenFile.WriteAsync(ctx.ProjectId, membership.Email, token, ct);
    if (stored is not null) await ctx.ReportAsync(1, 1, "");
    return stored is null
      ? new(ESyncStatus.Skipped, null, [], "A credencial local requer uma API com provisionamento local habilitado.")
      : new(ESyncStatus.Completed, null, []);
  }
}
