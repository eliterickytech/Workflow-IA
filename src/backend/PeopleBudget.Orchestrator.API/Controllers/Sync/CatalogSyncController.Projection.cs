using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.CatalogSync;
using PeopleBudget.Orchestrator.Application.Queries.CatalogSync;

namespace PeopleBudget.Orchestrator.API.Controllers.Sync;

/// <summary>
/// Projecao do conhecimento de uma atividade para o disco de um subprojeto (RIC-148/176) —
/// o que a CLI expunha como <c>ma sync</c>, <c>ma clean</c>, <c>ma gate</c> e <c>ma status</c>.
///
/// <para>Existia so na CLI porque a projecao e casca fina sobre a Application via MediatR, e o
/// <c>ma-hooks</c> — o executavel de linha de comando do projeto — e Native AOT e so referencia
/// <c>Shared</c>: ele fala por HTTP, nao por MediatR. Mover a capacidade para la exigia estes
/// endpoints de qualquer forma, entao o endpoint E o destino, e nao um passo intermediario.</para>
///
/// <para>Fica no <c>CatalogSyncController</c> junto de <c>activities/{issue}/artifacts</c>
/// porque e o mesmo assunto — o que a atividade materializa em disco e quais gates isso fecha.
/// Nao vai para a RAG.Api: projetar subconjunto de conhecimento por subprojeto e do
/// orquestrador, nao da recuperacao.</para>
/// </summary>
public partial class CatalogSyncController
{
  /// <summary>
  /// Projeta o subconjunto de conhecimento da atividade no diretorio do subprojeto
  /// (<c>ma sync</c>).
  /// </summary>
  /// <param name="issue">ISSUE da atividade.</param>
  /// <param name="request">Projeto, subprojeto, caminho de destino e agentes.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resultado da projecao.</returns>
  [HttpPost("activities/{issue}/projection")]
  public async Task<IActionResult> ProjectActivitySubset(
    string issue,
    [FromBody] ProjectActivitySubsetRequest request,
    CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(issue))
      return BadRequest(new { message = "Informe a ISSUE." });

    if (string.IsNullOrWhiteSpace(request.SubProjectRootPath))
      return BadRequest(new { message = "Informe o caminho de destino do subprojeto." });

    await Application.Services.SynchronizationProjectScope.ResolveAsync(_currentUser, request.ProjectId, ct);

    try
    {
      return Ok(await _mediator.Send(
        new ProjectActivitySubsetCommand(
          request.ProjectId,
          request.SubProjectId,
          request.SubProjectRootPath.Trim(),
          issue.Trim(),
          request.AgentIds ?? [],
          GetActorId()),
        ct));
    }
    catch (InvalidOperationException ex)
    {
      return Conflict(new { message = ex.Message });
    }
  }

  /// <summary>
  /// Remove do disco a projecao da atividade naquele subprojeto (<c>ma clean</c>).
  /// </summary>
  /// <param name="issue">ISSUE da atividade.</param>
  /// <param name="subProjectId">Subprojeto cuja projecao sai.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resultado da limpeza.</returns>
  [HttpDelete("activities/{issue}/projection/{subProjectId:guid}")]
  public async Task<IActionResult> CleanActivityProjection(
    string issue,
    Guid subProjectId,
    CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(issue))
      return BadRequest(new { message = "Informe a ISSUE." });

    try
    {
      return Ok(await _mediator.Send(
        new CleanActivityProjectionCommand(subProjectId, issue.Trim(), GetActorId()), ct));
    }
    catch (InvalidOperationException ex)
    {
      return Conflict(new { message = ex.Message });
    }
  }

  /// <summary>
  /// Marca um gate da atividade (<c>ma gate</c>).
  ///
  /// <para>Gate invalido responde <c>400</c> listando os aceitos, em vez de <c>500</c> por
  /// falha de conversao: quem chama digita o nome do gate a mao.</para>
  /// </summary>
  /// <param name="issue">ISSUE da atividade.</param>
  /// <param name="gate">Gate a marcar, por nome.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Estado da projecao apos a transicao.</returns>
  [HttpPost("activities/{issue}/gates/{gate}")]
  public async Task<IActionResult> TransitionActivityGate(
    string issue,
    string gate,
    CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(issue))
      return BadRequest(new { message = "Informe a ISSUE." });

    if (!TryParseGate(gate, out var parsed))
      return BadRequest(new
      {
        message = $"Gate '{gate}' invalido. Aceitos: {string.Join(", ", Enum.GetNames<EActivityGate>())}."
      });

    try
    {
      return Ok(await _mediator.Send(
        new TransitionActivityGateCommand(issue.Trim(), parsed, GetActorId()), ct));
    }
    catch (InvalidOperationException ex)
    {
      return Conflict(new { message = ex.Message });
    }
  }

  /// <summary>
  /// Estado da projecao da atividade naquele subprojeto (<c>ma status</c>).
  /// </summary>
  /// <param name="issue">ISSUE da atividade.</param>
  /// <param name="subProjectId">Subprojeto consultado.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Estado da projecao, ou 404 quando nao ha projecao para o par.</returns>
  [HttpGet("activities/{issue}/projection/{subProjectId:guid}")]
  public async Task<IActionResult> GetActivityProjectionStatus(
    string issue,
    Guid subProjectId,
    CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(issue))
      return BadRequest(new { message = "Informe a ISSUE." });

    var status = await _mediator.Send(
      new GetActivityProjectionStatusQuery(subProjectId, issue.Trim()), ct);

    return status is null ? NotFound() : Ok(status);
  }

  /// <summary>
  /// Converte o nome do gate, aceitando as formas que a CLI usava (<c>code-in-pr</c>,
  /// <c>artifacts-synced</c>, <c>rag-indexed</c>) alem do nome do enum.
  ///
  /// <para>Quem vinha da CLI digita com hifen; o enum e PascalCase. Recusar a forma antiga
  /// transformaria a migracao de comando para endpoint em quebra para quem ja automatizou.</para>
  /// </summary>
  /// <param name="value">Nome informado.</param>
  /// <param name="gate">Gate correspondente.</param>
  /// <returns>True quando o nome corresponde a um gate conhecido.</returns>
  private static bool TryParseGate(string? value, out EActivityGate gate)
  {
    gate = default;

    if (string.IsNullOrWhiteSpace(value))
      return false;

    var normalized = value.Replace("-", string.Empty).Replace("_", string.Empty).Trim();
    return Enum.TryParse(normalized, ignoreCase: true, out gate);
  }
}

/// <summary>Corpo de <c>POST activities/{issue}/projection</c>.</summary>
/// <param name="ProjectId">Projeto dono da atividade.</param>
/// <param name="SubProjectId">Subprojeto que recebe a projecao.</param>
/// <param name="SubProjectRootPath">Diretorio de destino, na maquina que roda a API.</param>
/// <param name="AgentIds">Agentes cujo conhecimento entra; vazio projeta o conjunto padrao.</param>
public sealed record ProjectActivitySubsetRequest(
  Guid ProjectId,
  Guid SubProjectId,
  string SubProjectRootPath,
  IReadOnlyCollection<Guid>? AgentIds);
