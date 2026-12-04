using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;

namespace PeopleBudget.Orchestrator.Application.Models.Rag;

/// <summary>
/// Um turno em duas versoes. <paramref name="Opening"/> se basta sozinho (todo o contexto);
/// <paramref name="Continuation"/> assume que a CLI ainda lembra dos turnos anteriores.
/// </summary>
/// <param name="CliSessionId">Sessao ja aberta em turnos anteriores, ou null para comecar uma.</param>
/// <param name="CliTool">
/// CLI dona da sessao. Se o provider default mudou desde o ultimo turno, o id nao vale mais
/// e o turno recomeca pelo <paramref name="Opening"/>.
/// </param>
public sealed record PromptTurn(
  string Opening,
  string? Continuation = null,
  Guid? CliSessionId = null,
  string? CliTool = null);

/// <summary>Resultado da geracao: o canal efetivamente usado e o texto bruto (null se
/// nao houve geracao), mais a sessao de CLI a reaproveitar no proximo turno.</summary>
public record PromptCompletionResult(
  ELlmChannel Channel,
  string? Output,
  Guid? CliSessionId = null,
  string? CliTool = null);
