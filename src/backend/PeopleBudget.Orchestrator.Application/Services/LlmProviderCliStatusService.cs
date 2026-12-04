using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Status das CLIs dos providers LIBERADOS ao usuario. A lista sai de
/// <c>users.projects[].llmProviders[]</c> cruzada com o catalogo do projeto: um provider que
/// existe no catalogo mas nao foi liberado nao aparece e nao e sondado.
///
/// <para>Este servico NAO cria vinculo. Ele criava — bastava abrir a tela para todos os
/// providers do escopo virarem entrada em <c>llmProviders[]</c>, o que apagava a diferenca
/// entre "liberado pelo admin" e "existe no catalogo" e enchia o documento do usuario com
/// providers que ele nunca recebeu. Conceder e ato do admin (RIC-149) ou do proprio usuario
/// em Configuracao pessoal.</para>
/// </summary>
public sealed class LlmProviderCliStatusService : ILlmProviderCliStatusService
{
  /// <summary>Prompt trivial do smoke de verificacao (mesmo default do restante).</summary>
  private const string SmokePrompt = "responda apenas OK";

  /// <summary>Validade de uma autenticacao ja VERIFICADA para as CLIs que so podem ser
  /// confirmadas por smoke (copilot/gemini). Dentro dela a verificacao automatica confia no
  /// snapshot; fora dela re-testa. O reteste explicito do usuario ignora esta janela.
  ///
  /// <para>Existe por custo e por estabilidade: o smoke do copilot e uma chamada real de LLM
  /// (medido: 12-19s e creditos por execucao). Rodar isso a cada carga de tela gastava dinheiro
  /// e transformava qualquer lentidao em "a conexao caiu".</para></summary>
  private static readonly TimeSpan VerifiedAuthTtl = TimeSpan.FromHours(12);

  private readonly IAiProviderRepository _providers;
  private readonly ICurrentUserService _currentUser;
  private readonly IUserRepository _users;
  private readonly ICliToolResolver _cliTools;
  private readonly ICliReadinessProbe _probe;
  private readonly ICliSmokeTester _smoke;
  private readonly IPrerequisiteRepository _prerequisites;

  public LlmProviderCliStatusService(
    IAiProviderRepository providers,
    ICurrentUserService currentUser,
    IUserRepository users,
    ICliToolResolver cliTools,
    ICliReadinessProbe probe,
    ICliSmokeTester smoke,
    IPrerequisiteRepository prerequisites)
  {
    _providers = providers;
    _currentUser = currentUser;
    _users = users;
    _cliTools = cliTools;
    _probe = probe;
    _smoke = smoke;
    _prerequisites = prerequisites;
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<LlmProviderCliStatusDto>> GetForUserAsync(
    Guid? projectId, CancellationToken ct = default)
  {
    var scope = await _currentUser.GetProjectScopeAsync(projectId, ct);

    var user = await LoadUserAsync(ct);
    var membership = user?.MembershipForProjectOrFirst(projectId?.ToString());
    var defaultId = user?.DefaultLlmProviderId?.Value;

    var refMap = BuildRefMap(membership);
    var providers = (await _providers.ListActiveAsync(ct))
      .ApplyScope(scope)
      .Where(provider => refMap.ContainsKey(provider.Id.Value))
      .ToList();

    var prereqByTool = await LoadPrereqKeysByToolAsync(ct);
    var dirty = false;
    var rows = new List<LlmProviderCliStatusDto>(providers.Count);

    foreach (var provider in providers)
    {
      var providerRef = refMap[provider.Id.Value];

      if (!providerRef.HasReadiness)
      {
        var (installed, authenticated, resolvedPath, detail, cliTool) = await ProbeAsync(provider.Id, allowSmoke: false, ct);

        providerRef.TrySetReadiness(installed, authenticated, detail);
        providerRef.SeedResolvedPathIfMissing(resolvedPath);
        dirty = true;

        rows.Add(BuildDto(provider, cliTool, providerRef.Installed ?? installed, providerRef.Authenticated,
          providerRef.ResolvedPath ?? resolvedPath, providerRef.Detail,
          providerRef.UpdatedAt, defaultId, providerRef, PrereqKey(prereqByTool, cliTool)));
      }
      else
      {
        var cliTool = await _cliTools.ResolveToolNameAsync(provider.Id, ct);
        rows.Add(BuildDto(provider, cliTool, providerRef.Installed ?? false, providerRef.Authenticated,
          providerRef.ResolvedPath, providerRef.Detail, providerRef.UpdatedAt, defaultId, providerRef,
          PrereqKey(prereqByTool, cliTool)));
      }
    }

    if (dirty && user is not null && membership is not null)
    {
      membership.SetLlmProviders(refMap.Values);
      await _users.UpdateAsync(user, ct);
    }

    return Order(rows);
  }

  /// <inheritdoc />
  public async Task<LlmProviderCliStatusDto?> ReprobeAsync(
    Guid providerId, Guid? projectId, bool forceSmoke = true, CancellationToken ct = default)
  {
    var provider = await _providers.GetByIdAsync(new AiProviderId(providerId), ct);
    if (provider is null) return null;

    var user = await LoadUserAsync(ct);
    var membership = user?.MembershipForProjectOrFirst(projectId?.ToString());
    var defaultId = user?.DefaultLlmProviderId?.Value;

    var refMap = BuildRefMap(membership);
    if (user is null || membership is null || !refMap.TryGetValue(providerId, out var providerRef))
      return null;

    var allowSmoke = forceSmoke || !providerRef.AuthenticationVerifiedWithin(VerifiedAuthTtl);
    var (installed, authenticated, resolvedPath, detail, cliTool) =
      await ProbeAsync(provider.Id, allowSmoke, ct);

    var wrote = providerRef.TrySetReadiness(installed, authenticated, detail);
    var seeded = providerRef.SeedResolvedPathIfMissing(resolvedPath);
    if (wrote || seeded)
    {
      membership.SetLlmProviders(refMap.Values);
      await _users.UpdateAsync(user, ct);
    }

    var prereqByTool = await LoadPrereqKeysByToolAsync(ct);
    return BuildDto(provider, cliTool, providerRef.Installed ?? installed, providerRef.Authenticated,
      providerRef.ResolvedPath ?? resolvedPath, providerRef.Detail,
      providerRef.UpdatedAt, defaultId, providerRef, PrereqKey(prereqByTool, cliTool));
  }

  private async Task<User?> LoadUserAsync(CancellationToken ct) =>
    _currentUser.UserId is Guid uid ? await _users.GetByIdAsync(new UserId(uid), ct) : null;

  private static Dictionary<Guid, UserLlmProviderRef> BuildRefMap(UserProjectMembership? membership) =>
    membership is null
      ? new Dictionary<Guid, UserLlmProviderRef>()
      : membership.LlmProviders
        .GroupBy(reference => reference.LlmProviderId.Value)
        .ToDictionary(group => group.Key, group => group.First());

  /// <summary>
  /// Sonda a CLI: instalado + autenticado via <see cref="ICliReadinessProbe"/>. Quando
  /// <paramref name="allowSmoke"/> e a auth ficou <b>nao verificavel</b> (null) mesmo
  /// instalada — caso do copilot, que guarda o token no credential store do Windows,
  /// fora do alcance do probe por env — cai para um SMOKE real (roda a CLI): responder
  /// prova que esta autenticada. Usado no reprobe, nao na carga em massa da tela.
  ///
  /// <para>O smoke so pode CONFIRMAR ou NEGAR; quando ele proprio nao conclui (null), a
  /// autenticacao continua "nao verificavel" e quem grava (<c>TrySetReadiness</c>) preserva
  /// o que ja estava verificado.</para>
  /// </summary>
  private async Task<(bool Installed, bool? Authenticated, string? ResolvedPath, string? Detail, string? CliTool)>
    ProbeAsync(AiProviderId providerId, bool allowSmoke, CancellationToken ct)
  {
    var cliTool = await _cliTools.ResolveToolNameAsync(providerId, ct);
    if (cliTool is null)
      return (false, false, null, "Provider nao mapeia para nenhuma CLI conhecida.", null);

    var readiness = await _probe.ProbeAsync(cliTool, ct);
    var authenticated = readiness.Authenticated;
    var detail = readiness.Detail;

    if (allowSmoke && readiness.Installed && authenticated is null)
    {
      var smoke = await _smoke.SmokeAsync(cliTool, SmokePrompt, ct);
      if (smoke == true)
      {
        authenticated = true;
        detail = "Verificado por teste de conexao (a CLI respondeu).";
      }
      else if (smoke == false)
      {
        authenticated = false;
        detail = "Teste de conexao falhou (a CLI nao respondeu).";
      }
    }

    return (readiness.Installed, authenticated, readiness.ResolvedPath, detail, cliTool);
  }

  /// <summary>Mapa cliTool -> chave do pre-requisito de CLI (para o botao "Instalar
  /// CLI" do slider), igual ao que o PreflightService monta.</summary>
  private async Task<IReadOnlyDictionary<string, string>> LoadPrereqKeysByToolAsync(CancellationToken ct) =>
    (await _prerequisites.ListActiveByKindAsync(EPrerequisiteKind.Cli, ct))
      .Where(item => !string.IsNullOrWhiteSpace(item.CliTool))
      .GroupBy(item => item.CliTool!, StringComparer.OrdinalIgnoreCase)
      .ToDictionary(group => group.Key, group => group.First().Key, StringComparer.OrdinalIgnoreCase);

  private static string? PrereqKey(IReadOnlyDictionary<string, string> map, string? cliTool)
    => cliTool is not null && map.TryGetValue(cliTool, out var key) ? key : null;

  private static LlmProviderCliStatusDto BuildDto(
    AiProvider provider, string? cliTool, bool installed, bool? authenticated,
    string? resolvedPath, string? detail, DateTime? updatedAt, Guid? defaultId,
    UserLlmProviderRef? providerRef, string? cliPrerequisiteKey) =>
    new(
      provider.Id.Value.ToString(),
      provider.Name,
      string.IsNullOrWhiteSpace(provider.DisplayName) ? provider.Name : provider.DisplayName!,
      provider.Icon,
      provider.Color,
      cliTool,
      installed,
      authenticated,
      resolvedPath,
      detail,
      updatedAt,
      defaultId == provider.Id.Value,
      !string.IsNullOrEmpty(providerRef?.ApiTokenEncrypted),
      cliPrerequisiteKey,
      providerRef?.PreferredChannel);

  private static IReadOnlyList<LlmProviderCliStatusDto> Order(List<LlmProviderCliStatusDto> rows) =>
    rows
      .OrderByDescending(row => row.IsDefault)
      .ThenBy(row => row.DisplayName, StringComparer.OrdinalIgnoreCase)
      .ToList();
}
