using PeopleBudget.Orchestrator.Shared.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Integrations;

/// <summary>
/// PONTO UNICO de resolucao de credencial de integracao (Jira, Azure DevOps, GitHub, ...).
///
/// <para>Regra que este contrato existe para tornar impossivel de burlar: credencial de
/// integracao e SEMPRE do usuario e SEMPRE vem do banco (<c>users.projects[].settings</c>).
/// Nao ha credencial compartilhada por catalogo, nao ha leitura de <c>appsettings</c> e nao ha
/// leitura de variavel de ambiente da maquina. Quem precisa de credencial pergunta aqui.</para>
///
/// <para>Antes disto, cada consumidor resolvia por conta propria — e com precedencias
/// diferentes: o servico de Jira do MCP caia na chave compartilhada do registro
/// <c>mcp_servers</c> quando nao achava a pessoal, enquanto a fabrica de cliente do Spec
/// Assistant so olhava a pessoal. A mesma pergunta tinha duas respostas dependendo de quem
/// perguntava, e uma delas usava a credencial de outra pessoa.</para>
///
/// <para>A credencial resolvida e usada no proprio orquestrador (tools nativas e gateway MCP) e
/// nunca vai para um processo filho como variavel de ambiente.</para>
/// </summary>
public interface IIntegrationCredentialProvider
{
  /// <summary>
  /// Credencial cadastrada pelo usuario para a integracao pedida, ou null quando nao ha
  /// cadastro utilizavel. Null nao e erro: o chamador decide se degrada ou avisa.
  /// </summary>
  /// <param name="kind">Chave canonica da integracao (ver <see cref="IntegrationEnvironment"/>).</param>
  /// <param name="userId">Dono da credencial.</param>
  /// <param name="projectId">Projeto do vinculo; null usa o vinculo unico ou o primeiro.</param>
  /// <param name="role">Papel do cadastro (ver <see cref="IntegrationRoles"/>); null aceita
  /// qualquer um. So importa para integracao cadastrada nos dois papeis com credenciais
  /// diferentes, como Azure DevOps.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task<IntegrationCredentialValues?> GetAsync(
    string kind,
    Guid userId,
    Guid? projectId = null,
    string? role = null,
    CancellationToken ct = default);

  /// <summary>
  /// Todas as credenciais cadastradas do usuario no projeto. E o que o transporte para
  /// processos filhos precisa: uma passada no banco em vez de uma por integracao.
  /// </summary>
  /// <param name="userId">Dono das credenciais.</param>
  /// <param name="projectId">Projeto do vinculo; null usa o vinculo unico ou o primeiro.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task<IReadOnlyList<IntegrationCredentialValues>> GetAllAsync(
    Guid userId,
    Guid? projectId = null,
    CancellationToken ct = default);
}
