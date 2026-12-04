using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Cli;

/// <summary>
/// Memoria de processo dos vereditos de <see cref="ICliModelProbe"/>, chaveada por
/// (cliTool, modelo). SINGLETON de proposito: a sondagem custa um turno da CLI e os
/// consumidores vivem em escopos por execucao — cache por escopo sondaria de novo a cada
/// disparo.
///
/// <para><b>Trade-off aceito:</b> com o worker de pe, mudanca no catalogo de modelos NAO e
/// repercutida — o par novo simplesmente nao esta no cache (o preflight le
/// <see cref="TryGet"/>, nao acha, e deixa passar) e um par corrigido continua com o
/// veredito antigo ate reiniciar o worker.</para>
/// </summary>
public interface ICliModelValidationCache
{
  /// <summary>
  /// Le o veredito JA conhecido, sem sondar. E o que o preflight usa: sondar dentro do
  /// disparo custaria dezenas de segundos de latencia na requisicao do operador. Ausencia
  /// no cache devolve <c>null</c> e, pela doutrina do tri-state, nao bloqueia nada.
  /// </summary>
  CliModelValidation? TryGet(string cliTool, string model);

  /// <summary>
  /// Devolve o veredito do par, sondando UMA unica vez por processo. Chamadas concorrentes
  /// para o mesmo par compartilham a mesma sondagem.
  /// </summary>
  Task<CliModelValidation> GetOrProbeAsync(
    string cliTool, string model, CancellationToken ct = default);
}
