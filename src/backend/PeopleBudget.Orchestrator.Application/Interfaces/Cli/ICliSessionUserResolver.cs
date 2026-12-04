using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Cli;

/// <summary>
/// Descobre de QUEM e a sessao que a CLI prestes a ser spawnada deve usar (RIC-136).
///
/// Existe porque o processo filho — CLI do provider e, dentro dela, o <c>ma-hooks</c> —
/// precisa agir com a identidade do dono da execucao, e nao adivinhar. O backend sabe
/// essa resposta; o hook, sozinho, nao saberia.
///
/// Deliberadamente ambiente (nao parametro): <c>ICliSessionManager.Start</c> e
/// <c>RunToCompletionAsync</c> tem varios chamadores — MAF, refinador de spec, Q&amp;A de
/// conhecimento — e nenhum deles tem relacao com identidade. Passar o usuario por
/// parametro contaminaria toda essa cadeia.
/// </summary>
public interface ICliSessionUserResolver
{
  /// <summary>Guid do usuario dono do contexto atual, ou null quando nao ha um
  /// (ex.: rotina interna sem requisicao nem execucao reivindicada).</summary>
  Guid? Resolve();
  Guid? ResolveProjectId();
}
