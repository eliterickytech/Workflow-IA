namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Estado de um item de base runtime no preflight (Fase 0).</summary>
public record PreflightItemDto(
  string Key,
  string Kind,
  bool Present,
  string? Detail,
  bool Installable);

/// <summary>Resultado da Fase 0 (base runtime). <see cref="AllPresent"/> indica se
/// nao ha nada a instalar antes de seguir.</summary>
public record BasePreflightDto(IReadOnlyList<PreflightItemDto> Items)
{
  public bool AllPresent => Items.All(item => item.Present);
}

/// <summary>Prontidao de um provider para o usuario logado (Fase 1). <see cref="Functional"/>
/// e o veredito final: status (claude/codex) ou smoke test (copilot/gemini).</summary>
public record ProviderPreflightDto(
  string ProviderId,
  string Name,
  string DisplayName,
  string? CliTool,
  bool IsDefault,
  bool IsRegistered,
  bool CliInstalled,
  bool? Authenticated,
  bool? Functional,
  string? Detail,
  string? CliPrerequisiteKey = null);

/// <summary>Resultado da Fase 1. O gate de subida e <see cref="Ready"/>: a LLM
/// default do usuario e obrigatoria e a CLI dela precisa estar funcional. O
/// <see cref="DefaultProviderId"/> vem da configuracao do usuario (pode ser null
/// quando ele ainda nao escolheu um default).</summary>
public record UserPreflightDto(
  IReadOnlyList<ProviderPreflightDto> Providers,
  string? DefaultProviderId)
{
  /// <summary>Usuario escolheu uma LLM default (obrigatoria para liberar o sistema).</summary>
  public bool DefaultConfigured => !string.IsNullOrWhiteSpace(DefaultProviderId);

  /// <summary>Veredito funcional da CLI do provider DEFAULT (status ou smoke test).
  /// Null quando nao ha default configurado ou o default esta fora do escopo do usuario.</summary>
  public bool? DefaultFunctional =>
    Providers.FirstOrDefault(provider => provider.IsDefault)?.Functional;

  /// <summary>Gate de subida: LLM default configurada E com a CLI funcional.</summary>
  public bool Ready => DefaultConfigured && DefaultFunctional == true;

  /// <summary>Compatibilidade: existe ao menos um provider funcional. NAO e o gate
  /// (o gate e <see cref="Ready"/>, ancorado no default).</summary>
  public bool HasFunctionalProvider => Providers.Any(provider => provider.Functional == true);
}

/// <summary>
/// Veredito consolidado do gate de configuracao pos-login (RIC-157). Combina o Gate 1
/// (descoberta de caminhos) e o Gate 2 (LLM funcional) para a UI decidir, em uma unica
/// chamada, se abre o modal de descoberta e/ou trava os menus.
/// </summary>
/// <param name="NeedsPathDiscovery">Gate 1: o usuario ainda nao tem caminhos de ferramentas
/// persistidos nesta maquina — a UI deve rodar a descoberta.</param>
/// <param name="Ready">O provider LLM default esta configurado e funcional (gate de subida).</param>
/// <param name="Exempt">Administrador ou Administrador Global — nunca e travado pelo Gate 2.</param>
/// <param name="Locked">Gate 2 ativo: usuario NAO isento e SEM LLM funcional. A UI trava
/// todos os menus exceto Configuracao Pessoal e exibe o alerta.</param>
public record PreflightGateDto(
  bool NeedsPathDiscovery,
  bool Ready,
  bool Exempt,
  bool Locked);

/// <summary>Resultado da instalacao de um pre-requisito user-scoped.</summary>
public record InstallResultDto(string Key, bool Success, string? Detail);

/// <summary>Evento de passo do preflight enviado ao cliente (log textual + barra de
/// progressao). <see cref="Status"/> = nome de EPreflightStepStatus.</summary>
public record PreflightStepEvent(
  string Key,
  string Label,
  string Status,
  int Index,
  int Total,
  string? Detail);
