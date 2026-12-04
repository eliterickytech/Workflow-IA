using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Models.Cli;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Cli;

/// <summary>
/// Prontidao de providers para o usuario atual — dois metodos independentes:
/// API Key (token cifrado do usuario) e Sessao CLI (instalada + autenticada no
/// host). Fonte unica da regra: usado tanto pela UI (habilitar so o que da pra
/// usar) quanto pela barreira de preflight no disparo.
/// </summary>
public interface ILlmProviderReadinessService
{
  /// <summary>Prontidao de todos os providers ativos no escopo do usuario.</summary>
  Task<IReadOnlyList<LlmProviderReadinessDto>> ListAsync(
    Guid? projectId, CancellationToken ct = default);

  /// <summary>Prontidao de um provider especifico; <c>null</c> se nao existir.</summary>
  Task<LlmProviderReadinessDto?> GetAsync(
    AiProviderId providerId, CancellationToken ct = default);

  /// <summary>
  /// Barreira de preflight. Lanca <c>DomainException</c> com razao acionavel
  /// quando o provider nao da pra usar — evitando criar execucao que morreria
  /// em <c>Failed</c>. NAO bloqueia quando a autenticacao e apenas
  /// <b>nao verificavel</b> (tri-state <c>null</c>), so quando e verificado
  /// negativo.
  ///
  /// <para>Cobre DUAS reprovacoes: a CLI inutilizavel (ausente ou nao autenticada) e o
  /// MODELO PADRAO do provider recusado pela CLI — este ultimo lido do
  /// <see cref="ICliModelValidationCache"/>, que so tem resposta para os pares ja sondados
  /// no start do worker. Mesma doutrina de tri-state nos dois casos.</para>
  /// </summary>
  Task EnsureUsableAsync(AiProviderId providerId, CancellationToken ct = default, string? routeMode = null);
}
