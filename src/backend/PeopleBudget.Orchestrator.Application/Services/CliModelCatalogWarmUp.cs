using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Notifications;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider;
using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Aquecimento do cache de validade de modelo (<see cref="ICliModelCatalogWarmUp"/>).
///
/// <para>Sonda o MODELO PADRAO de cada provider ativo que mapeia para uma CLI: e ele que a
/// execucao usa quando o agente nao escolhe outro. Sondar o catalogo inteiro custaria um turno
/// de CLI por modelo cadastrado a cada boot do worker (so o provider copilot tem dezessete).</para>
///
/// <para><b>Padrao recusado nao fica recusado.</b> O nome que a CLI aceita depende da conta
/// logada nela, nao do catalogo: uma conta sem acesso ao modelo recusa <c>gpt-5.4</c> e aceita
/// <c>auto</c>. Quando o padrao e recusado, os demais modelos habilitados do provider sao
/// sondados, <c>auto</c> primeiro (e o unico que toda conta aceita), e o primeiro aceito vira o
/// novo padrao, persistido no catalogo e avisado no sino. Sem isso, cada boot repetiria o mesmo
/// aviso e todo disparo pelo provider seria recusado no preflight ate alguem editar o catalogo
/// no Portal.</para>
///
/// <para>Fica de fora o modelo fixado no proprio agente (<c>agent.llmConfiguration.modelName</c>),
/// que vence o padrao do provider na resolucao: o preflight nao sabe qual agente vai rodar
/// cada passo.</para>
///
/// <para>Sequencial de proposito: cada sondagem spawna uma CLI, e disparar todas juntas no
/// boot competiria com as execucoes que o worker acabou de readotar.</para>
/// </summary>
public sealed class CliModelCatalogWarmUp : ICliModelCatalogWarmUp
{
  /// <summary>Nome do modelo que delega a escolha a propria CLI; aceito por qualquer conta.</summary>
  public const string AutoModelName = "auto";

  /// <summary>Prefixo da origem da notificacao: uma por provider, atualizada no lugar.</summary>
  public const string DefaultChangedSourcePrefix = "llm-default-changed:";

  /// <summary>Rota do Portal onde o padrao do provider e editado.</summary>
  public const string ProvidersRoute = "/llm_providers";

  private const int MembersPageSize = 200;

  private readonly IAiProviderRepository _providers;
  private readonly ICliModelValidationCache _cache;
  private readonly IUserRepository _users;
  private readonly INotificationService _notifications;
  private readonly ILogger<CliModelCatalogWarmUp> _logger;

  public CliModelCatalogWarmUp(
    IAiProviderRepository providers,
    ICliModelValidationCache cache,
    IUserRepository users,
    INotificationService notifications,
    ILogger<CliModelCatalogWarmUp> logger)
  {
    _providers = providers;
    _cache = cache;
    _users = users;
    _notifications = notifications;
    _logger = logger;
  }

  /// <inheritdoc />
  public async Task<int> WarmUpAsync(CancellationToken ct = default)
  {
    var providers = await _providers.ListActiveAsync(ct);
    var probed = 0;

    foreach (var provider in providers)
    {
      ct.ThrowIfCancellationRequested();

      var tool = CliToolCatalog.ByProviderName(provider.Name)?.ToolName;
      var model = provider.DefaultModel?.Name;
      if (tool is null || string.IsNullOrWhiteSpace(model)) continue;

      var validation = await _cache.GetOrProbeAsync(tool, model, ct);
      probed++;

      if (validation.Accepted == false)
      {
        probed += await RecoverDefaultAsync(provider, tool, model, validation, ct);
        continue;
      }

      _logger.LogInformation(
        "Modelo '{Model}' do provider '{Provider}' na CLI '{Tool}': {Verdict}. {Detail}",
        model, provider.Name, tool,
        validation.Accepted == true ? "aceito" : "nao verificavel", validation.Detail);
    }

    return probed;
  }

  /// <summary>
  /// Procura, entre os demais modelos habilitados, um que a CLI aceite e o promove a padrao.
  /// Devolve quantas sondagens extras fez. Sem candidato aceito, o aviso original fica: o
  /// preflight continua recusando o provider e o catalogo precisa de uma pessoa.
  /// </summary>
  private async Task<int> RecoverDefaultAsync(
    AiProvider provider, string tool, string refused, CliModelValidation refusal, CancellationToken ct)
  {
    var extra = 0;

    foreach (var candidate in FallbackCandidates(provider))
    {
      ct.ThrowIfCancellationRequested();

      var verdict = await _cache.GetOrProbeAsync(tool, candidate.Name, ct);
      extra++;
      if (verdict.Accepted != true) continue;

      provider.SetDefaultModel(candidate.Id);
      await _providers.UpdateAsync(provider, ct);

      _logger.LogInformation(
        "Modelo '{Refused}' do provider '{Provider}' foi recusado pela CLI '{Tool}' ({Detail}); "
        + "'{Fallback}' aceito e promovido a padrao do provider.",
        refused, provider.Name, tool, refusal.Detail, candidate.Name);

      await NotifyDefaultChangedAsync(provider, refused, candidate.Name, ct);
      return extra;
    }

    _logger.LogWarning(
      "Modelo '{Model}' do provider '{Provider}' foi RECUSADO pela CLI '{Tool}': {Detail} "
      + "Nenhum outro modelo habilitado foi aceito; disparos com esse provider serao recusados "
      + "no preflight ate o catalogo ser corrigido.",
      refused, provider.Name, tool, refusal.Detail);

    return extra;
  }

  /// <summary>Habilitados, fora o padrao atual, com <c>auto</c> na frente: e o unico cuja
  /// aceitacao nao depende do plano da conta, entao e a sondagem mais barata de acertar.</summary>
  private static IEnumerable<AiModel> FallbackCandidates(AiProvider provider)
    => provider.Models
      .Where(model => model.IsEnabled && !model.IsDefault)
      .OrderByDescending(model => string.Equals(model.Name, AutoModelName, StringComparison.OrdinalIgnoreCase))
      .ThenBy(model => model.Name, StringComparer.OrdinalIgnoreCase);

  /// <summary>Avisa quem pode corrigir: os membros do projeto do provider, ou todos os
  /// usuarios ativos quando o provider e compartilhado. Uma notificacao por (usuario,
  /// provider), atualizada no lugar se o padrao mudar de novo.</summary>
  private async Task NotifyDefaultChangedAsync(
    AiProvider provider, string refused, string promoted, CancellationToken ct)
  {
    try
    {
      var scope = provider.ProjectId is { } projectId ? new ProjectId(projectId) : null;
      var (users, total) = await _users.ListAsync(scope, null, isActive: true, null, 1, MembersPageSize, ct: ct);
      if (total > MembersPageSize)
        _logger.LogWarning("Provider '{Provider}': {Total} usuarios; avisando so os primeiros {Page}.",
          provider.Name, total, MembersPageSize);

      var sourceKey = DefaultChangedSourcePrefix + provider.Id.Value.ToString("D");
      var title = $"Modelo padrao do provider {provider.DisplayName ?? provider.Name} trocado para '{promoted}'";
      var content =
        $"A CLI recusou o modelo '{refused}' para a conta logada nesta maquina, entao o orquestrador "
        + $"promoveu '{promoted}' a padrao do provider. Para voltar a um modelo explicito, escolha outro "
        + "padrao em Provedores de LLM ou faca login na CLI com uma conta que tenha acesso ao modelo.";

      foreach (var user in users)
      {
        var targetProject = provider.ProjectId
          ?? user.Projects.FirstOrDefault(m => m.IsActive)?.ProjectId.Value;
        if (targetProject is not { } project)
          continue;

        await _notifications.UpsertBySourceAsync(
          user.Id.Value, project, sourceKey, title, content,
          ENotificationCategory.Warning, ProvidersRoute, ct);
      }
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex,
        "Padrao do provider '{Provider}' trocado para '{Promoted}', mas o aviso no sino falhou.",
        provider.Name, promoted);
    }
  }
}
