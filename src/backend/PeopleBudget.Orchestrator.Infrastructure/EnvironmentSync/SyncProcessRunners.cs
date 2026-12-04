using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

/// <summary>Contexto de um run da Sincronizacao do Ambiente (RIC-197).
/// <c>ReportAsync(index, total, currentItem)</c> publica o progresso por item do
/// grupo — a base do contador assertivo da tela.</summary>
public sealed record SyncContext(
  Guid UserId,
  Guid ProjectId,
  string RepoRoot,
  IReadOnlySet<string> LiberatedTools,
  Func<int, int, string, Task> ReportAsync)
{
  /// <summary>Perfil de capacidades do usuario (RIC-201): tracker, repositorio,
  /// projeto e harnesses configurados. Os runners de catalogo entregam apenas os
  /// itens cujo `requires` e satisfeito por este perfil. Default = Empty (so
  /// universais), garantindo falha segura quando o perfil nao foi resolvido.</summary>
  public CatalogReadInspection? Inspection { get; init; }

  public Domain.ValueObjects.UserCapabilityProfile CapabilityProfile { get; init; }
    = Domain.ValueObjects.UserCapabilityProfile.Empty;

  /// <summary>Recorte de projeto do run: a Sincronizacao do Ambiente e sempre de UM
  /// projeto — o ativo do usuario. Sem este recorte o <c>AccessibleProjectIds</c> do
  /// escopo fica nulo, o <c>AllowsProject</c> libera tudo e o scan varre
  /// <c>.ai/&lt;outros-slugs&gt;/</c> junto: conteudo de produto alheio entra na lista e,
  /// pior, item do outro projeto sem par no disco vira orfao candidato a remocao.
  ///
  /// <para>O compartilhado nao depende disto: <c>.ai/_shared/**</c> e <c>.ai/hooks/**</c>
  /// sao varridos incondicionalmente pelas familias, entao continuam listados e
  /// sincronizados quando o contentHash divergir.</para>
  ///
  /// <para><see cref="Guid.Empty"/> preserva a semantica de execucao de sistema
  /// (warm-up de boot, verificacao de saude), que segue enxergando todos.</para></summary>
  public IReadOnlyCollection<Guid>? AccessibleProjectIds
    => ProjectId == Guid.Empty ? null : new[] { ProjectId };
}

public sealed record SyncProcessOutcome(
  ESyncStatus Status,
  string? ContentHash,
  IReadOnlyList<string> TargetPaths,
  string? Error = null,
  int? DriftCount = null);

/// <summary>Estrategia por processo do catalogo (plan do modulo): cada runner sabe
/// materializar UM grupo de arquivos, comparando por hash canonico e gravando so em
/// divergencia (UTF-8 sem BOM).</summary>
public interface ISyncProcessRunner
{
  string Key { get; }
  Task<SyncProcessOutcome> RunAsync(SyncContext ctx, CancellationToken ct);
  Task<SyncProcessOutcome?> InspectAsync(SyncContext ctx, CancellationToken ct)
    => Task.FromResult<SyncProcessOutcome?>(null);
}

/// <summary>Utilitarios de escrita compartilhados pelos runners.</summary>
internal static class SyncFileWriter
{
  private static readonly System.Text.UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

  /// <summary>Grava apenas quando o conteudo canonico difere. Retorna true se gravou.</summary>
  public static async Task<bool> WriteIfChangedAsync(
    ICanonicalContentHasher hasher, string repoRoot, string relativePath, string content, CancellationToken ct)
  {
    var absolute = Path.Combine(repoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
    string? existing = File.Exists(absolute) ? await File.ReadAllTextAsync(absolute, ct) : null;
    if (existing is not null && hasher.Canonicalize(existing) == hasher.Canonicalize(content))
      return false;

    Directory.CreateDirectory(Path.GetDirectoryName(absolute)!);
    await File.WriteAllTextAsync(absolute, content, Utf8NoBom, ct);
    return true;
  }
}

/// <summary>Processo `read-inputs`: os insumos (providers liberados + permissoes) ja
/// foram resolvidos pelo servico ao montar o <see cref="SyncContext"/>; este runner
/// so confirma a leitura (nao grava nada).</summary>
public sealed class ReadInputsRunner : ISyncProcessRunner
{
  public string Key => EnvironmentSyncCatalog.ReadInputs;

  public async Task<SyncProcessOutcome> RunAsync(SyncContext ctx, CancellationToken ct)
  {
    await ctx.ReportAsync(1, 1, "providers e permissoes");
    return new SyncProcessOutcome(ESyncStatus.Completed, null, Array.Empty<string>());
  }
}

internal static class HarnessSkills
{
  private static readonly IReadOnlyDictionary<string, string> SkillsDirByTool =
    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
      ["claude"] = ".claude/skills",
      ["copilot"] = ".github/skills",
      ["codex"] = AgentsSkillsDir,
      ["gemini"] = AgentsSkillsDir,
      ["kiro"] = ".kiro/skills",
    };

  /// <summary>Pasta de projeto do padrao Agent Skills: Codex le direto; Gemini a aceita como alias
  /// de <c>.gemini/skills</c>.</summary>
  public const string AgentsSkillsDir = ".agents/skills";

  internal static List<string> HarnessDirectories(SyncContext ctx) => SkillsDirByTool
      .Where(kv => ctx.LiberatedTools.Contains(kv.Key))
      .Select(kv => kv.Value)
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList();

  internal static async Task<List<Skill>> ApplicableSkillsAsync(ISkillRepository skills, SyncContext ctx, CancellationToken ct)
    => (await skills.FindAsync(new ActiveSkillSpecification(), ct))
      .Where(s => !string.IsNullOrWhiteSpace(s.Content))
      .Where(s => ctx.ProjectId == Guid.Empty || s.BelongsToOrShared(ctx.ProjectId))
      .Where(s => Domain.ValueObjects.CapabilityMatcher.IsApplicable(s.Requires, ctx.CapabilityProfile))
      .OrderBy(s => s.Name, StringComparer.Ordinal)
      .ToList();

}

/// <summary>Delega a UMA familia do CatalogSync (fonte unica de render/escrita) o
/// grupo de arquivos do processo: Scan enumera os itens, Export grava os divergentes.
/// Usado por `mcp-config` e `subproject-instructions`.</summary>
public sealed class CatalogFamilyDelegatingRunner : ISyncProcessRunner
{
  private readonly IEnumerable<ICatalogSyncFamily> _families;
  private readonly ICanonicalContentHasher _hasher;
  private readonly string _familyName;

  public string Key { get; }

  public Task<SyncProcessOutcome?> InspectAsync(SyncContext ctx, CancellationToken ct)
    => SyncProcessInspection.InspectFamilyAsync(_families, _hasher, _familyName, ctx, ct);

  public CatalogFamilyDelegatingRunner(
    IEnumerable<ICatalogSyncFamily> families,
    ICanonicalContentHasher hasher,
    string key,
    string familyName)
  {
    _families = families;
    _hasher = hasher;
    Key = key;
    _familyName = familyName;
  }

  public async Task<SyncProcessOutcome> RunAsync(SyncContext ctx, CancellationToken ct)
  {
    var family = _families.FirstOrDefault(f =>
      string.Equals(f.Family, _familyName, StringComparison.OrdinalIgnoreCase));
    if (family is null)
      return new SyncProcessOutcome(
        ESyncStatus.Failed, null, Array.Empty<string>(), $"Familia '{_familyName}' nao registrada.");

    var scope = new CatalogSyncScope(ctx.UserId, ctx.ProjectId)
    {
      CapabilityProfile = ctx.CapabilityProfile,
      AccessibleProjectIds = ctx.AccessibleProjectIds,
      ReportProgress = item => ctx.ReportAsync(0, 0, item)
    };
    var items = (await family.ScanAsync(ctx.RepoRoot, scope, null, ct))
      .Where(i => i.DbContent is not null)
      .ToList();
    if (items.Count == 0)
      return new SyncProcessOutcome(
        ESyncStatus.Skipped, null, Array.Empty<string>(), "Nenhum item aplicavel no catalogo.");

    var index = 0;
    await ctx.ReportAsync(index, items.Count, "");
    foreach (var item in items)
    {
      item.FileHash = item.FileComparable is null ? null : _hasher.ComputeHash(item.FileComparable);
      item.DbHash = item.DbComparable is null ? null : _hasher.ComputeHash(item.DbComparable);
      var drift = item.FileContent is null
        || _hasher.Canonicalize(item.FileComparable) != _hasher.Canonicalize(item.DbComparable);
      if (drift)
        await family.ExportAsync(item, ctx.RepoRoot, ctx.UserId, ct);
      await ctx.ReportAsync(++index, items.Count, item.SourcePath);
    }

    var aggregateHash = _hasher.ComputeHash(
      string.Join("\n", items.Select(i => _hasher.ComputeHash(i.DbContent))));
    return new SyncProcessOutcome(
      ESyncStatus.Completed, aggregateHash, items.Select(i => i.SourcePath).ToList());
  }
}

public sealed class LessonsLearnedSyncRunner(ICatalogSyncService catalogSync) : ISyncProcessRunner
{
  public string Key => EnvironmentSyncCatalog.LessonsLearned;

  public async Task<SyncProcessOutcome> RunAsync(SyncContext ctx, CancellationToken ct)
  {
    var scope = new CatalogSyncScope(ctx.UserId, ctx.ProjectId)
    {
      OnlyFamily = LessonsLearnedCatalogSyncFamily.FamilyName,
      ReportItemProgress = ctx.ReportAsync,
      CapabilityProfile = ctx.CapabilityProfile,
      AccessibleProjectIds = ctx.AccessibleProjectIds
    };
    var result = await catalogSync.RunAsync(ECatalogSyncMode.Apply, ctx.UserId, scope, ct: ct);
    if (!result.RepoAvailable)
      return new(ESyncStatus.Failed, null, [], "Repositorio indisponivel para sincronizar licoes aprendidas.");

    var pending = result.Items.Where(item => item.Action is "conflict" or "failed" or "skipped" or "pending-removal").ToList();
    if (pending.Count > 0)
      return new(ESyncStatus.Failed, null, [],
        $"{pending.Count} licao(oes) pendente(s): " + string.Join(", ", pending.Select(item => item.Key)));
    return new(ESyncStatus.Completed, null, []);
  }
}

/// <summary>Processo `record`: o fechamento (persistencia do aggregate + UpdatedAt) e
/// feito pelo servico; este runner marca o encerramento do run na lista.</summary>
public sealed class RecordRunner : ISyncProcessRunner
{
  public string Key => EnvironmentSyncCatalog.Record;

  public async Task<SyncProcessOutcome> RunAsync(SyncContext ctx, CancellationToken ct)
  {
    await ctx.ReportAsync(1, 1, "user_sync_control");
    return new SyncProcessOutcome(ESyncStatus.Completed, null, Array.Empty<string>());
  }
}
