namespace PeopleBudget.Orchestrator.Application.Interfaces.Auth;

/// <summary>
/// Emite a identidade da sessao que o processo filho (CLI e, por heranca, o <c>ma-hooks</c>)
/// recebe no ambiente — nunca em arquivo (RIC-260).
///
/// <para>Substitui <c>~/.peoplebudget/sessions/{userId}.env</c>, que gravava Bearer JWT em
/// texto claro. A premissa da RIC-136 que autorizava o arquivo ("a aplicacao roda na maquina
/// do proprio usuario, a protecao e a permissao do arquivo") vale no desktop de uma pessoa e
/// e falsa em VPS multiusuario, que e o destino do produto.</para>
///
/// <para>O token e emitido <b>por spawn</b>, com vida curta, e nao e o mesmo que o navegador
/// usa: cada processo recebe uma credencial propria, escopada ao par usuario/projeto daquela
/// execucao. Vazar o ambiente de um processo nao entrega a sessao do Portal.</para>
/// </summary>
public interface ISessionTokenIssuer
{
  /// <summary>
  /// Variaveis de identidade da sessao, prontas para o ambiente do processo: token,
  /// dono, validade e email. Dicionario vazio quando nao ha como emitir — o chamador
  /// nao deve inventar credencial nem cair para arquivo.
  /// </summary>
  /// <param name="userId">Dono da sessao.</param>
  /// <param name="projectId">Projeto ativo, que entra como escopo no token.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task<IReadOnlyDictionary<string, string>> IssueAsync(
    Guid userId,
    Guid projectId,
    CancellationToken ct = default);
}
