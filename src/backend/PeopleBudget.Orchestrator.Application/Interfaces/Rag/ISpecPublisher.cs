using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Publica um refinamento no tracker do projeto (Jira): converte o artefato
/// para JIRA WIKI MARKUP, ATUALIZA a descricao (nunca adiciona), preenche o
/// rodape do template ({usuario}/{porcentagem}/{pendencias}/{versao}) e
/// versiona (semver: publish comum = minor++; publish com certeza 100 =
/// major++ e minor/patch zerados).
/// Regras de gate: certeza &lt; 50 nao publica; 50-99 exige consentimento.
/// </summary>
public interface ISpecPublisher
{
  Task<SpecPublishOutcome> PublishAsync(
    Guid refinementId, string userId, bool acceptPartial, CancellationToken ct = default);
}
