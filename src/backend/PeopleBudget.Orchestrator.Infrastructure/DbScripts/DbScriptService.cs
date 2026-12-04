using System.Text.Json;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Interfaces.DbScripts;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Shared.IO;

namespace PeopleBudget.Orchestrator.Infrastructure.DbScripts;

/// <summary>
/// Regras do cadastro e do pedido de execucao. A execucao em si roda no
/// <see cref="DbScriptExecutor"/>, em background.
///
/// <para><b>Escrita so depois do dry-run.</b> O <c>apply</c> exige um dry-run concluido pelo mesmo
/// usuario, na mesma versao do script, no mesmo ambiente e tenant e com os mesmos parametros, ha
/// menos de <see cref="DryRunValidity"/>. Editar o script depois do dry-run invalida o apply: o
/// que foi conferido nao e mais o que vai rodar.</para>
/// </summary>
public sealed partial class DbScriptService(
  IDbScriptStore store,
  IDbScriptRunQueue queue,
  IDbScriptRunNotifier notifier,
  IProductDatabaseEnvironments environments,
  IProjectRepository projects,
  IDatadogRumClient? datadog = null) : IDbScriptService
{
  public static readonly TimeSpan DryRunValidity = TimeSpan.FromMinutes(60);
  private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

  [GeneratedRegex("^[A-Z][A-Z0-9]+-[0-9]+$")]
  private static partial Regex IssuePattern();

  public Task<IReadOnlyList<DbScript>> ListAsync(Guid projectId, bool includeInactive, CancellationToken ct)
    => store.ListAsync(projectId, includeInactive, ct);

  public async Task<DbScript> GetAsync(Guid projectId, string idOrKey, CancellationToken ct)
  {
    var script = Guid.TryParse(idOrKey, out var id)
      ? await store.GetAsync(id, ct)
      : await store.GetByKeyAsync(projectId, idOrKey.Trim(), ct);
    return script is not null && script.ProjectId == projectId
      ? script
      : throw new DomainException($"Script '{idOrKey}' nao encontrado neste projeto. Use db_script_list para ver os disponiveis.");
  }

  public async Task<DbScript> CreateAsync(Guid projectId, DbScriptInput input, DbScriptActor actor, CancellationToken ct)
  {
    Require(actor);
    input = Normalize(input);
    Validate(input);
    if (await store.GetByKeyAsync(projectId, input.Key, ct) is not null)
      throw new DuplicateResourceException("script", "key", $"Ja existe um script com a chave '{input.Key}'.");

    var now = DateTime.UtcNow;
    var script = new DbScript(Guid.NewGuid(), projectId, input.Key, input.Name, input.Description ?? string.Empty,
      input.Category ?? string.Empty, 1, input.IsActive, input.Capabilities, input.Environments, input.Parameters, input.Steps,
      null, actor.UserId, now, actor.UserId, now);
    await store.InsertAsync(script, ct);
    await store.InsertVersionAsync(new DbScriptVersion(Guid.NewGuid(), script.Id, script.Version, script, actor.UserId, now), ct);
    return script;
  }

  public async Task<DbScript> UpdateAsync(Guid projectId, Guid id, DbScriptInput input, DbScriptActor actor, CancellationToken ct)
  {
    Require(actor);
    var current = await GetAsync(projectId, id.ToString(), ct);
    input = Normalize(input);
    Validate(input);
    if (!string.Equals(current.Key, input.Key, StringComparison.Ordinal)
        && await store.GetByKeyAsync(projectId, input.Key, ct) is not null)
      throw new DuplicateResourceException("script", "key", $"Ja existe um script com a chave '{input.Key}'.");

    var now = DateTime.UtcNow;
    var updated = current with
    {
      Key = input.Key,
      Name = input.Name,
      Description = input.Description ?? string.Empty,
      Category = input.Category ?? string.Empty,
      IsActive = input.IsActive,
      Capabilities = input.Capabilities,
      Environments = input.Environments,
      Parameters = input.Parameters,
      Steps = input.Steps,
      Version = current.Version + 1,
      UpdatedBy = actor.UserId,
      UpdatedAt = now,
    };
    await store.ReplaceAsync(updated, ct);
    await store.InsertVersionAsync(new DbScriptVersion(Guid.NewGuid(), updated.Id, updated.Version, updated, actor.UserId, now), ct);
    return updated;
  }

  public async Task DeactivateAsync(Guid projectId, Guid id, DbScriptActor actor, CancellationToken ct)
  {
    Require(actor);
    var current = await GetAsync(projectId, id.ToString(), ct);
    if (!current.IsActive) return;
    var now = DateTime.UtcNow;
    var updated = current with { IsActive = false, Version = current.Version + 1, UpdatedBy = actor.UserId, UpdatedAt = now };
    await store.ReplaceAsync(updated, ct);
    await store.InsertVersionAsync(new DbScriptVersion(Guid.NewGuid(), updated.Id, updated.Version, updated, actor.UserId, now), ct);
  }

  public async Task<IReadOnlyList<DbScriptVersion>> ListVersionsAsync(Guid projectId, Guid id, CancellationToken ct)
  {
    var script = await GetAsync(projectId, id.ToString(), ct);
    return await store.ListVersionsAsync(script.Id, ct);
  }

  public async Task<DbScriptRun> StartRunAsync(DbScriptRunRequest request, DbScriptActor actor, CancellationToken ct)
  {
    Require(actor);
    var environment = (request.Environment ?? string.Empty).Trim().ToLowerInvariant();
    if (!DbScriptEnvironments.All.Contains(environment))
      throw new DomainException($"Ambiente '{request.Environment}' invalido. Use: {string.Join(", ", DbScriptEnvironments.All)}.");

    var script = await GetAsync(request.ProjectId, request.ScriptKey, ct);
    if (!script.IsActive)
      throw new DomainException($"O script '{script.Key}' esta inativo. Converta e ative no Portal antes de executar.");
    if (!script.AllowsEnvironment(environment))
      throw new DomainException($"O script '{script.Key}' nao pode rodar em '{environment}'. Ambientes permitidos: {string.Join(", ", script.Environments)}.");

    var mode = DbScriptRunModes.All.FirstOrDefault(m => string.Equals(m, request.Mode?.Trim(), StringComparison.OrdinalIgnoreCase))
      ?? throw new DomainException($"Modo '{request.Mode}' invalido. Use: {string.Join(", ", DbScriptRunModes.All)}.");
    if (script.Writes && mode == DbScriptRunModes.Extract)
      throw new DomainException($"O script '{script.Key}' grava dados: rode primeiro em '{DbScriptRunModes.DryRun}' e depois '{DbScriptRunModes.Apply}'.");
    if (!script.Writes && mode != DbScriptRunModes.Extract)
      throw new DomainException($"O script '{script.Key}' so le dados: use o modo '{DbScriptRunModes.Extract}'.");
    if (!script.Writes && !script.Can(DbScriptCapabilities.Extraction))
      throw new DomainException($"O script '{script.Key}' nao tem a competencia de extracao.");

    var parameters = CanonicalParameters(script, request.Parameters);
    var tenantName = "Datadog RUM";
    var tenantDatabase = "";
    DatadogRumDefinition? rumDefinition = null;
    if (script.IsDatadog)
    {
      if (datadog is null) throw new DomainException("Executor MCP Datadog indisponivel.");
      var values = new Dictionary<string, MongoDB.Bson.BsonValue>();
      foreach (var parameter in script.Parameters.Where(p => parameters.ContainsKey(p.Name)))
      {
        using var document = JsonDocument.Parse(parameters[parameter.Name]);
        values[parameter.Name] = DbScriptTemplate.Convert(parameter, document.RootElement).Value;
      }
      var definition = DatadogRumDefinition.Resolve(script.Steps.Single(), values);
      rumDefinition = definition;
      tenantName = definition.TenantName;
      await datadog.EnsureReadyAsync(actor.UserId, request.ProjectId, ct);
    }
    else
    {
      var tenant = (await environments.OpenAsync(request.ProjectId, environment, ct)).ResolveTenant(request.Tenant);
      tenantName = tenant.SmallName ?? tenant.ClientName;
      tenantDatabase = tenant.Database;
    }

    var createdAt = DateTime.UtcNow;
    var window = rumDefinition?.Until(createdAt);
    var issue = string.IsNullOrWhiteSpace(request.Issue) ? null : request.Issue.Trim().ToUpperInvariant();
    if (issue is not null && !IssuePattern().IsMatch(issue))
      throw new DomainException($"ISSUE '{request.Issue}' invalida (esperado no formato ABC-123).");

    DbScriptRun? dryRun = null;
    if (mode == DbScriptRunModes.Apply)
      dryRun = await RequireDryRunAsync(request, script, environment, tenantDatabase, parameters, actor, ct);

    var outputDirectory = await OutputDirectoryAsync(request.ProjectId, issue, request.OutputPath, dryRun, ct);

    var run = new DbScriptRun(
      Guid.NewGuid(), request.ProjectId, script.Id, script.Key, script.Version, environment,
      tenantName, tenantDatabase, parameters, mode, dryRun?.Id, issue ?? dryRun?.Issue,
      outputDirectory, DbScriptRunStatuses.Queued, new DbScriptRunProgress(0, 0, 0, null), [], [],
      actor.UserId, request.Origin, DbScriptRunQueue.HostName, createdAt, null, null, null,
      window is null ? null : new DbScriptReadWindow(window.From, window.To));
    await store.InsertRunAsync(run, ct);
    await notifier.RunChangedAsync(run, ct);
    queue.Enqueue(run.Id);
    return run;
  }

  public async Task<DbScriptRun> GetRunAsync(Guid projectId, Guid runId, CancellationToken ct)
  {
    var run = await store.GetRunAsync(runId, ct);
    return run is not null && run.ProjectId == projectId
      ? run
      : throw new DomainException($"Execucao '{runId}' nao encontrada neste projeto.");
  }

  public Task<IReadOnlyList<DbScriptRun>> ListRunsAsync(Guid projectId, Guid? scriptId, int limit, CancellationToken ct)
    => store.ListRunsAsync(projectId, scriptId, limit, ct);

  public async Task<DbScriptRun> WaitRunAsync(Guid projectId, Guid runId, int stepPercent, TimeSpan timeout, CancellationToken ct)
  {
    var step = Math.Clamp(stepPercent, 1, 100);
    var run = await GetRunAsync(projectId, runId, ct);
    var target = (run.Progress.Percent / step + 1) * step;
    var deadline = DateTime.UtcNow + timeout;
    while (!DbScriptRunStatuses.IsFinal(run.Status) && run.Progress.Percent < target && DateTime.UtcNow < deadline)
    {
      await Task.Delay(PollInterval, ct);
      run = await GetRunAsync(projectId, runId, ct);
    }
    return run;
  }

  public async Task<DbScriptRun> CancelRunAsync(Guid projectId, Guid runId, DbScriptActor actor, CancellationToken ct)
  {
    Require(actor);
    var run = await GetRunAsync(projectId, runId, ct);
    if (DbScriptRunStatuses.IsFinal(run.Status)) return run;
    if (run.Status == DbScriptRunStatuses.Running && queue.Cancel(runId))
      return run;

    var cancelled = run with { Status = DbScriptRunStatuses.Cancelled, FinishedAt = DateTime.UtcNow, Error = "Cancelada antes de comecar." };
    await store.ReplaceRunAsync(cancelled, ct);
    await notifier.RunChangedAsync(cancelled, ct);
    return cancelled;
  }

  /// <summary>Valores na forma canonica (JSON), validados contra a declaracao do script.</summary>
  internal static IReadOnlyDictionary<string, string> CanonicalParameters(
    DbScript script, IReadOnlyDictionary<string, JsonElement> raw)
  {
    var unknown = raw.Keys.Where(k => script.Parameters.All(p => !string.Equals(p.Name, k, StringComparison.Ordinal))).ToList();
    if (unknown.Count > 0)
      throw new DomainException($"Parametro(s) desconhecido(s) para '{script.Key}': {string.Join(", ", unknown)}. "
        + $"Aceitos: {string.Join(", ", script.Parameters.Select(p => $"{p.Name} ({p.Type})"))}.");

    var result = new Dictionary<string, string>(StringComparer.Ordinal);
    var missing = new List<string>();
    foreach (var parameter in script.Parameters)
    {
      if (!raw.TryGetValue(parameter.Name, out var value) || DbScriptTemplate.IsEmpty(value))
      {
        if (parameter.Required) missing.Add($"{parameter.Name} ({parameter.Type})");
        continue;
      }
      try
      {
        result[parameter.Name] = DbScriptTemplate.Convert(parameter, value).Canonical;
      }
      catch (ArgumentException ex)
      {
        throw new DomainException(ex.Message);
      }
    }
    if (missing.Count > 0)
      throw new DomainException($"Parametro(s) obrigatorio(s) ausente(s): {string.Join(", ", missing)}.");
    return result;
  }

  private async Task<DbScriptRun> RequireDryRunAsync(DbScriptRunRequest request, DbScript script, string environment,
    string tenantDatabase, IReadOnlyDictionary<string, string> parameters, DbScriptActor actor, CancellationToken ct)
  {
    if (request.DryRunId is not Guid dryRunId)
      throw new DomainException("O apply exige o dryRunId de um dry-run concluido com os mesmos dados.");
    var dryRun = await GetRunAsync(request.ProjectId, dryRunId, ct);

    string? problem = dryRun switch
    {
      { Mode: not DbScriptRunModes.DryRun } => "a execucao informada nao e um dry-run",
      { Status: not DbScriptRunStatuses.Succeeded } => $"o dry-run nao concluiu com sucesso (status {dryRun.Status})",
      _ when dryRun.ScriptId != script.Id => "o dry-run e de outro script",
      _ when dryRun.ScriptVersion != script.Version => $"o script mudou depois do dry-run (v{dryRun.ScriptVersion} -> v{script.Version})",
      _ when dryRun.Environment != environment => $"o dry-run foi em '{dryRun.Environment}'",
      _ when dryRun.TenantDatabase != tenantDatabase => $"o dry-run foi no tenant '{dryRun.Tenant}'",
      _ when dryRun.RequestedBy != actor.UserId => "o dry-run foi feito por outro usuario",
      _ when !SameParameters(dryRun.Parameters, parameters) => "os parametros sao diferentes dos do dry-run",
      _ when dryRun.FinishedAt is not DateTime finished || DateTime.UtcNow - finished > DryRunValidity
        => $"o dry-run tem mais de {DryRunValidity.TotalMinutes:0} minutos",
      _ => null,
    };
    if (problem is not null)
      throw new DomainException($"Apply recusado: {problem}. Rode um novo dry-run.");

    var applied = (await store.ListRunsAsync(request.ProjectId, script.Id, 200, ct)).FirstOrDefault(r =>
      r.DryRunId == dryRunId && r.Status is not (DbScriptRunStatuses.Failed or DbScriptRunStatuses.Cancelled));
    if (applied is not null)
      throw new DomainException($"Este dry-run ja foi aplicado (execucao {applied.Id}). Rode um novo dry-run.");
    return dryRun;
  }

  private static bool SameParameters(IReadOnlyDictionary<string, string> a, IReadOnlyDictionary<string, string> b)
    => a.Count == b.Count && a.All(pair => b.TryGetValue(pair.Key, out var value) && value == pair.Value);

  /// <summary>Com ISSUE: <c>data/{slug}/out/{ISSUE}/extracoes</c>. Sem ISSUE: a pasta informada,
  /// que precisa existir e aceitar escrita. No apply sem pasta, a do dry-run.</summary>
  private async Task<string> OutputDirectoryAsync(Guid projectId, string? issue, string? outputPath, DbScriptRun? dryRun, CancellationToken ct)
  {
    if (!string.IsNullOrWhiteSpace(outputPath))
      return EnsureWritable(outputPath.Trim());
    if (issue is not null)
    {
      var root = RepositoryRootLocator.TryLocate()
        ?? throw new DomainException("Raiz do repositorio nao encontrada para gravar em data/{slug}/out/{ISSUE}. Informe o caminho de saida.");
      var project = await projects.GetByIdAsync(new ProjectId(projectId), ct)
        ?? throw new DomainException("Projeto nao encontrado.");
      var directory = Path.Combine(root, "data", project.Slug, "out", issue, "extracoes");
      Directory.CreateDirectory(directory);
      return directory;
    }
    if (dryRun is not null)
      return EnsureWritable(dryRun.OutputDirectory);
    throw new DomainException("Sem ISSUE associada: informe o caminho da pasta onde o arquivo sera salvo (outputPath).");
  }

  private static string EnsureWritable(string path)
  {
    if (!Path.IsPathFullyQualified(path))
      throw new DomainException($"Caminho de saida '{path}' precisa ser absoluto (ex.: C:\\Extracoes).");
    if (!Directory.Exists(path))
      throw new DomainException($"A pasta '{path}' nao existe nesta maquina.");
    var probe = Path.Combine(path, $".db-script-{Guid.NewGuid():N}.tmp");
    try
    {
      File.WriteAllText(probe, string.Empty);
      File.Delete(probe);
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
    {
      throw new DomainException($"Sem permissao de escrita em '{path}'.");
    }
    return path;
  }

  private static void Require(DbScriptActor actor)
  {
    if (!actor.CanUseScripts)
      throw new DbScriptForbiddenException("Scripts de banco: acesso so para Desenvolvedor e Administrador.");
  }

  private static void Validate(DbScriptInput input)
  {
    var errors = DbScriptValidator.Validate(input);
    if (errors.Count > 0)
      throw new DomainException("Script invalido:\n- " + string.Join("\n- ", errors));
  }

  private static DbScriptInput Normalize(DbScriptInput input) => input with
  {
    Key = (input.Key ?? string.Empty).Trim(),
    Name = (input.Name ?? string.Empty).Trim(),
    Description = input.Description?.Trim(),
    Category = input.Category?.Trim(),
    Capabilities = (input.Capabilities ?? []).Select(c => c.Trim().ToLowerInvariant()).Distinct().ToList(),
    Environments = (input.Environments ?? []).Select(e => e.Trim().ToLowerInvariant()).Distinct().ToList(),
    Parameters = (input.Parameters ?? []).Select(p => p with { Name = p.Name.Trim(), Type = p.Type.Trim().ToLowerInvariant() }).ToList(),
    Steps = (input.Steps ?? []).Select(s => s with
    {
      Id = s.Id.Trim(),
      Kind = DbScriptStepKinds.All.FirstOrDefault(k => string.Equals(k, s.Kind?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? s.Kind,
      Collection = s.Collection.Trim(),
      Columns = s.Columns?.Select(c => c.Trim()).Where(c => c.Length > 0).ToList() is { Count: > 0 } cols ? cols : null,
    }).ToList(),
  };
}
