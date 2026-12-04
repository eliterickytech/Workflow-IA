using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Domain.Aggregates.Prerequisite;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Descobre os caminhos das ferramentas de CLI/runtime desta maquina delegando ao
/// <see cref="ICliExecutableResolver"/> — o unico componente que sabe varrer o PATH e
/// escolher o binario certo. A lista de ferramentas vem do catalogo <c>prerequisites</c>:
/// itens <c>Cli</c> usam o <c>CliTool</c>; itens <c>Runtime</c> derivam o binario do primeiro
/// token do <c>DetectCommand</c> (ex.: <c>node -v</c> -&gt; <c>node</c>) quando ele e uma
/// palavra simples — itens sem binario derivavel (ex.: WebView2, detectado por
/// <c>reg query</c>) sao ignorados (RIC-156).
///
/// <para>A descoberta e deliberadamente CEGA ao que ja esta cadastrado no usuario: ela roda
/// com <c>userId: null</c> para reportar o que existe na maquina, e nao o que o usuario ja
/// escolheu. Quem decide o que persistir e o handler do comando.</para>
///
/// <para><b>Escopo por permissao.</b> Ferramentas de ambiente (node/dotnet/git) sao sempre
/// procuradas — sao pre-requisito do orquestrador, nao de um provider. Ja as 4 CLIs de LLM so
/// entram quando LIBERADAS ao usuario (<see cref="IUserLlmGrants"/>). Sondar a maquina atras
/// de uma CLI que a pessoa nao pode usar nao tem consumidor e ainda gravaria caminho de
/// provider nao concedido.</para>
/// </summary>
public sealed class CliPathDiscoveryService : ICliPathDiscoveryService
{
  /// <summary>Primeiros tokens de <c>DetectCommand</c> que NAO sao o binario da ferramenta e sim
  /// uma sonda do SO (ex.: WebView2 e detectado por <c>reg query</c>). Itens assim nao tem
  /// caminho lancavel a descobrir e sao ignorados.</summary>
  private static readonly HashSet<string> NonToolProbes =
    new(StringComparer.OrdinalIgnoreCase) { "reg", "powershell", "pwsh", "cmd", "where", "wmic" };

  private readonly IPrerequisiteRepository _prerequisites;
  private readonly ICliExecutableResolver _executables;
  private readonly IUserLlmGrants _grants;

  public CliPathDiscoveryService(
    IPrerequisiteRepository prerequisites,
    ICliExecutableResolver executables,
    IUserLlmGrants grants)
  {
    _prerequisites = prerequisites;
    _executables = executables;
    _grants = grants;
  }

  public async Task<IReadOnlyList<ToolPathDiscovery>> DiscoverAsync(CancellationToken ct = default)
  {
    var targets = await ResolveTargetsAsync(ct);
    var results = new List<ToolPathDiscovery>(targets.Count);

    foreach (var (tool, binary) in targets)
    {
      var path = (await _executables.ResolveAsync(binary, userId: null, ct))?.FullPath;
      results.Add(new ToolPathDiscovery(tool, path, path is not null));
    }

    return results;
  }

  private async Task<IReadOnlyList<(string Tool, string Binary)>> ResolveTargetsAsync(CancellationToken ct)
  {
    var grantedCliTools = await _grants.CliToolsForCurrentUserAsync(projectId: null, ct);
    var targets = new List<(string Tool, string Binary)>();
    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    foreach (var kind in new[] { EPrerequisiteKind.Runtime, EPrerequisiteKind.Cli })
    {
      foreach (var item in await _prerequisites.ListActiveByKindAsync(kind, ct))
      {
        var binary = DeriveBinary(item);
        if (binary is null) continue;

        var tool = (item.CliTool ?? binary).Trim().ToLowerInvariant();
        if (CliToolCatalog.IsLlmTool(tool) && !grantedCliTools.Contains(tool)) continue;
        if (seen.Add(tool)) targets.Add((tool, binary));
      }
    }

    return targets;
  }

  /// <summary>Binario a resolver: o <c>CliTool</c> para CLIs; para runtime, o primeiro token
  /// do <c>DetectCommand</c> quando e uma palavra simples (letras/digitos/-/_). Null quando
  /// nao ha binario derivavel.</summary>
  internal static string? DeriveBinary(Prerequisite item)
  {
    if (!string.IsNullOrWhiteSpace(item.CliTool))
      return item.CliTool.Trim().ToLowerInvariant();

    var first = item.DetectCommand
      .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
      .FirstOrDefault();

    if (string.IsNullOrWhiteSpace(first)) return null;
    if (!first.All(c => char.IsLetterOrDigit(c) || c == '-' || c == '_')) return null;

    var binary = first.ToLowerInvariant();
    return NonToolProbes.Contains(binary) ? null : binary;
  }
}
