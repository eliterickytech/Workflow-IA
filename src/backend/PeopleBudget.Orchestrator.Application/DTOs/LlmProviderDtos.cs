using PeopleBudget.Orchestrator.Domain.Aggregates.User;

namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Item do catalogo de provedores LLM para a UI (sem segredo). A chave
/// e cadastrada por usuario, cifrada, em users.projects[].llmProviders[].apiToken.</summary>
public record LlmProviderDto(
  string Id,
  string Name,
  string DisplayName,
  string? Icon,
  string? Color,
  IReadOnlyList<LlmModelDto> Models);

/// <summary>Modelo do catalogo do provider (RIC-215). <c>IsEnabled</c> controla se
/// pode ser escolhido; <c>IsDefault</c> marca o que a execucao usa quando ninguem
/// escolhe — e sempre exatamente um entre os habilitados.</summary>
public record LlmModelDto(
  string Id,
  string Name,
  string DisplayName,
  bool IsEnabled,
  bool IsDefault,
  int? MaxTokens,
  decimal? InputCostPer1MUsd,
  decimal? OutputCostPer1MUsd);

/// <summary>Estado desejado de UM modelo, enviado pela tela de gestao. O conjunto
/// substitui o catalogo do provider: modelo ausente da lista e removido.</summary>
public record LlmModelInput(
  string Name,
  string? DisplayName = null,
  bool IsEnabled = true,
  bool IsDefault = false,
  int? MaxTokens = null,
  decimal? InputCostPer1MUsd = null,
  decimal? OutputCostPer1MUsd = null);

/// <summary>Prontidao de um provider para o usuario atual (RIC-117 Fase 1).
/// Os dois metodos sao independentes: <c>ApiKeyReady</c> (token cifrado do
/// usuario, deterministico) e a dupla <c>CliInstalled</c>/<c>CliAuthenticated</c>
/// (sessao da CLI no host). <c>CliDetail</c> traz a razao acionavel quando nao
/// esta pronto.</summary>
public record LlmProviderReadinessDto(
  string ProviderId,
  string Name,
  string DisplayName,
  string? CliTool,
  bool ApiKeyReady,
  bool CliInstalled,
  bool? CliAuthenticated,
  string? CliDetail)
{
  /// <summary>Local, Worker remoto e API de inferencia sao prontidoes independentes.</summary>
  public IReadOnlyList<LlmExecutionChannelDto>? ExecutionChannels { get; init; }
  /// <summary>Canal de execucao resultante ("None" | "ApiKey" | "Cli"), pela regra unica
  /// <see cref="LlmChannelPolicy"/>: chave de API tem precedencia; senao a CLI quando
  /// instalada e autenticada. A UI usa para rotear/habilitar sem reimplementar a regra.</summary>
  public string Channel =>
    LlmChannelPolicy.Resolve(ApiKeyReady, CliInstalled, CliAuthenticated).ToString();
}

public sealed record LlmExecutionChannelDto(string Channel, bool Ready, bool Configured,
  string Authentication, string? Executor, IReadOnlyList<string> Capabilities, string Detail);

/// <summary>
/// Linha da tela "Provedores LLM" (Configuracao Pessoal). Diferente da prontidao
/// ao vivo (<see cref="LlmProviderReadinessDto"/>), este DTO reflete o SNAPSHOT
/// gravado em <c>users.projects[].llmProviders[]</c>: a tela CARREGA do banco e o
/// probe so roda na 1a vez (<see cref="UpdatedAt"/> null) ou no re-teste do slider.
/// </summary>
public record LlmProviderCliStatusDto(
  string ProviderId,
  string Name,
  string DisplayName,
  string? Icon,
  string? Color,
  string? CliTool,
  bool Installed,
  bool? Authenticated,
  string? ResolvedPath,
  string? Detail,
  DateTime? UpdatedAt,
  bool IsDefault,
  bool HasApiToken,
  string? CliPrerequisiteKey,
  string? PreferredChannel = null);
