using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
namespace PeopleBudget.Orchestrator.Application.Models.Cli;

/// <summary>
/// Prontidao de uma CLI no host onde o backend roda. <paramref name="Installed"/>
/// e deterministico (executavel resolve no PATH).
/// <paramref name="Authenticated"/> e <b>tri-state</b> de proposito:
/// <c>true</c> = verificado pronto; <c>false</c> = verificado NAO pronto;
/// <c>null</c> = <b>nao verificavel</b> (a CLI nao expoe status e a credencial
/// vive fora do alcance, ex.: copilot no credential store do Windows).
/// A barreira de preflight so deve bloquear em <c>false</c> — bloquear em
/// <c>null</c> produziria falso-negativo.
/// </summary>
public sealed record CliReadiness(
  bool Installed,
  bool? Authenticated,
  string? Detail,
  string? ResolvedPath = null);
