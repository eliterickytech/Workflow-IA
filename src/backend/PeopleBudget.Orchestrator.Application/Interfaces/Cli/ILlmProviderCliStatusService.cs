using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Models.Cli;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Cli;

/// <summary>
/// Status das CLIs dos provedores LLM para a tela "Provedores LLM" (Configuracao
/// Pessoal). Diferente da prontidao ao vivo (<c>ILlmProviderReadinessService</c>,
/// que sonda a cada chamada e alimenta o gate de execucao/preflight), este servico
/// CARREGA do banco (<c>users.projects[].llmProviders[]</c>) e so sonda a CLI na
/// 1a vez (snapshot vazio) ou quando o usuario re-testa/reautentica no slider —
/// eliminando o probe a cada abertura da tela.
/// </summary>
public interface ILlmProviderCliStatusService
{
  /// <summary>Linhas da grid: catalogo + snapshot do banco. Providers sem snapshot
  /// (1a vez) sao sondados uma vez e persistidos; os demais vem direto do banco.</summary>
  Task<IReadOnlyList<LlmProviderCliStatusDto>> GetForUserAsync(
    Guid? projectId, CancellationToken ct = default);

  /// <summary>
  /// Re-sonda a CLI de UM provider e regrava o snapshot. Null se o provider nao existe
  /// no catalogo ou nao esta liberado ao usuario.
  /// </summary>
  /// <param name="forceSmoke">
  /// True = reteste EXPLICITO do usuario (slider): roda o smoke sempre que o status nao for
  /// verificavel por subcomando. False = verificacao de FUNDO (pos-login): so roda o smoke se
  /// nao houver autenticacao verificada e recente.
  ///
  /// <para>A distincao existe porque o smoke e uma chamada real de LLM: em fundo, a cada carga
  /// de tela, ele custava creditos e qualquer lentidao virava "conexao caiu" na cara do usuario.</para>
  /// </param>
  Task<LlmProviderCliStatusDto?> ReprobeAsync(
    Guid providerId, Guid? projectId, bool forceSmoke = true, CancellationToken ct = default);
}
