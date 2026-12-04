using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Bootstrap;

/// <summary>
/// Ciclo de vida dos arquivos de bootstrap por projeto (RIC-280): o <c>AGENTS.md</c> generico da
/// raiz e o <c>.ai/&lt;slug&gt;/PROJECT.md</c> do projeto. Renderizar a partir do catalogo,
/// versionar no banco, avisar no sino quem esta com algum arquivo local defasado e apagar o aviso
/// quando a pessoa sincroniza. NENHUM metodo escreve em disco.
/// </summary>
public interface IBootstrapDocumentService
{
  /// <summary>
  /// Re-renderiza os arquivos de bootstrap do projeto. Cria cada documento na primeira vez (copia
  /// do modelo compartilhado), incrementa a versao de um arquivo quando o texto final dele muda e,
  /// havendo qualquer mudanca, acende o aviso no sino de todos os membros ativos do projeto.
  /// Devolve os documentos renderizados; lista vazia quando o projeto nao existe ou quando a carga
  /// inicial dos modelos nao rodou.
  /// </summary>
  Task<IReadOnlyList<BootstrapDocumentDto>> RefreshProjectAsync(Guid projectId, Guid actor, CancellationToken ct = default);

  /// <summary>
  /// Re-renderiza os projetos afetados por uma mudanca de catalogo: com <paramref name="projectId"/>
  /// so aquele; sem (item compartilhado, <c>ProjectId</c> nulo) todos os projetos ativos. Falha e
  /// registrada em log, nunca propagada: quem chama acabou de salvar um workflow, agente ou MCP, e
  /// o salvamento nao pode ser desfeito por um problema de renderizacao.
  /// </summary>
  Task RefreshAffectedAsync(Guid? projectId, Guid actor, CancellationToken ct = default);

  /// <summary>Documentos renderizados do projeto; lista vazia se nenhum foi renderizado ainda.</summary>
  Task<IReadOnlyList<BootstrapDocumentDto>> GetForProjectAsync(Guid projectId, CancellationToken ct = default);

  /// <summary>Texto de um modelo: o compartilhado (<paramref name="projectId"/> nulo) ou a
  /// sobrescrita do projeto, quando houver. Nulo quando o modelo nao existe.</summary>
  /// <param name="templateName">Nome do modelo: <c>AGENTS.md</c> ou <c>PROJECT.md</c>.</param>
  Task<BootstrapTemplateDto?> GetTemplateAsync(string templateName, Guid? projectId, CancellationToken ct = default);

  /// <summary>
  /// Substitui o texto de um modelo e re-renderiza os afetados. Com <paramref name="projectId"/>
  /// nulo edita o modelo compartilhado (todos os projetos sem sobrescrita sao re-renderizados);
  /// com projeto, grava a sobrescrita daquele projeto — texto vazio remove a sobrescrita e o
  /// projeto volta a seguir o modelo compartilhado. O <c>AGENTS.md</c> e generico: nao aceita
  /// sobrescrita de projeto nem marcador de projeto.
  /// </summary>
  /// <param name="templateName">Nome do modelo: <c>AGENTS.md</c> ou <c>PROJECT.md</c>.</param>
  Task<BootstrapTemplateDto> UpdateTemplateAsync(
    string templateName, Guid? projectId, string? template, Guid actor, CancellationToken ct = default);

  /// <summary>
  /// Compara o hash de cada arquivo local com o da versao corrente do projeto e, se algum
  /// divergir (ou nao existir), acende o aviso no sino do usuario com a rota da Sincronizacao do
  /// Ambiente; se todos coincidirem, apaga o aviso. Chamado apos o login. Nunca lanca: o login nao
  /// pode falhar por causa de um aviso.
  /// </summary>
  Task NotifyIfOutdatedAsync(Guid userId, Guid projectId, CancellationToken ct = default);

  /// <summary>Apaga o aviso do usuario para o projeto. Chamado quando a sincronizacao acabou de
  /// gravar os arquivos em disco.</summary>
  Task MarkMaterializedAsync(Guid userId, Guid projectId, CancellationToken ct = default);
}
