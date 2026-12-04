using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Commands.AskAi;
using PeopleBudget.Orchestrator.Application.Commands.Rag;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.RAG.Api.Controllers;

/// <summary>
/// Superficie unica do RAG.
///
/// <para>Substitui quatro controllers que faziam trabalho irmao com nomes de familias
/// diferentes — <c>api/RAG</c>, <c>api/Knowledge</c>, <c>api/DocumentKnowledge</c> e
/// <c>api/knowledge-admin</c> —, entre eles TRES rotas distintas de reindexacao. Quem
/// integrava descobria por tentativa qual chamar.</para>
///
/// <para>As duas buscas ficam lado a lado de proposito: <c>searchSemantic</c> usa vetores,
/// <c>searchTextSearch</c> usa termos. A segunda ja existia como degradacao interna e nunca
/// tinha sido exposta — separa-las permite comparar as estrategias sobre o mesmo corpus.</para>
///
/// <para>O que NAO esta aqui: <c>ask</c> e historico de conversa. Aquilo e o "Pergunte para
/// IA" do Portal, produto que CONSOME o RAG — mora na API do orquestrador.</para>
/// </summary>
[Authorize]
[ApiController]
[Route("api/rag")]
public class RagController(
  IMediator mediator,
  IRagIndexReader reader,
  PeopleBudget.Orchestrator.RAG.Jobs.IRagJobQueue jobs,
  PeopleBudget.Orchestrator.RAG.Embeddings.IOpenAIConnectionResolver connectionResolver,
  PeopleBudget.Orchestrator.Application.Interfaces.ICurrentUserService currentUser)
  : ControllerBase
{
  /// <summary>Busca por proximidade de significado (vetores + rerank).</summary>
  /// <param name="request">Consulta e quantidade desejada.</param>
  /// <returns>Trechos ordenados por relevancia.</returns>
  [HttpPost("searchSemantic")]
  public async Task<ActionResult<IReadOnlyList<RAGSearchResultDto>>> SearchSemantic(
    [FromBody] SearchDocumentsRequest request)
    => Ok(await mediator.Send(new SearchDocumentsQuery(request.Query, request.TopK)));

  /// <summary>Busca por termo, sem embedding. Comparacao e caminho sem chave de API.</summary>
  /// <param name="request">Consulta, quantidade e lane opcional.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Trechos que casam por palavra-chave.</returns>
  [HttpPost("searchTextSearch")]
  public async Task<ActionResult<IReadOnlyList<KeywordKnowledgeHit>>> SearchTextSearch(
    [FromBody] SearchTextRequest request,
    CancellationToken ct)
    => Ok(await mediator.Send(new SearchTextQuery(request.Query, request.TopK, request.Mode), ct));

  /// <summary>
  /// Indexa um caminho — arquivo ou pasta — em nome de um projeto. O RAG le o disco, fatia e
  /// vetoriza; quem chama nao precisa saber nada disso.
  /// </summary>
  /// <param name="request">Caminho, projeto e opcoes de varredura.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Quantos arquivos entraram e os ids gerados.</returns>
  [HttpPost("documents")]
  public async Task<ActionResult<IndexPathResult>> IndexDocuments(
    [FromBody] IndexPathRequest request,
    CancellationToken ct)
    => Ok(await mediator.Send(
      new IndexPathCommand(
        request.Path, request.ProjectId, request.Category, request.Recursive, request.Extensions),
      ct));

  /// <summary>Lista o que esta indexado, com filtro e paginacao.</summary>
  /// <param name="category">Categoria a filtrar.</param>
  /// <param name="search">Texto a procurar na origem.</param>
  /// <param name="page">Pagina, base 1.</param>
  /// <param name="pageSize">Itens por pagina (1 a 100).</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Pagina de documentos indexados.</returns>
  [HttpGet("documents")]
  public async Task<IActionResult> ListDocuments(
    [FromQuery] string? category,
    [FromQuery] string? search,
    [FromQuery] int page = 1,
    [FromQuery] int pageSize = 20,
    CancellationToken ct = default)
    => Ok(await reader.ListDocumentsAsync(
      category, search, Math.Max(1, page), Math.Clamp(pageSize, 1, 100), ct));

  /// <summary>Detalhe de um documento pela origem.</summary>
  /// <param name="source">Caminho de origem do documento.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>O documento, ou 404.</returns>
  [HttpGet("documents/detail")]
  public async Task<IActionResult> GetDocument([FromQuery] string source, CancellationToken ct)
    => await reader.GetDocumentAsync(source, ct) is { } dto ? Ok(dto) : NotFound();

  /// <summary>
  /// Reindexa em lote as fontes cadastradas. E a UNICA rota de reindexacao — antes havia tres.
  /// </summary>
  /// <param name="request">Filtro de categoria e opcao de reindexacao total.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resumo do que foi reindexado.</returns>
  [HttpPost("reindex")]
  public async Task<IActionResult> Reindex(
    [FromBody] ReindexDocumentKnowledgeRequest request,
    CancellationToken ct)
    => Ok(await mediator.Send(new ReindexDocumentKnowledgeCommand(request), ct));

  /// <summary>
  /// Enfileira a reindexacao e responde na hora, sem esperar o trabalho terminar.
  ///
  /// <para>Reindexar 947 arquivos leva cerca de 10 minutos: requisicao HTTP nao espera isso, e
  /// a tela nao pode ficar pendurada. O trabalho roda no <c>RagJobRunner</c> e o andamento sai
  /// em <c>GET jobs/{id}</c>.</para>
  ///
  /// <para>O usuario que disparou viaja no trabalho, porque a chave de embedding e credencial
  /// pessoal: sem ela o trabalho gravaria chunk sem vetor.</para>
  ///
  /// <para>Disparo repetido devolve o trabalho JA em andamento, com <c>200</c> em vez de
  /// <c>202</c> — dois cliques no botao nao enfileiram duas reindexacoes.</para>
  /// </summary>
  /// <param name="request">Filtro de categoria e opcao de reindexacao total.</param>
  /// <returns>O trabalho enfileirado, ou o que ja estava em curso.</returns>
  [HttpPost("reindex/queue")]
  public IActionResult QueueReindex([FromBody] ReindexDocumentKnowledgeRequest? request)
  {
    var job = jobs.Enqueue(new PeopleBudget.Orchestrator.RAG.Jobs.RagJob
    {
      Id = Guid.NewGuid(),
      Kind = PeopleBudget.Orchestrator.RAG.Jobs.ERagJobKind.Reindex,
      UserIdOrEmail = CurrentUser(),
      ProjectId = RequiredProject(),
      Categories = request?.Categories?.ToList() ?? [],
      Force = request?.ForceFullReindex ?? false
    });

    return job.Status == PeopleBudget.Orchestrator.RAG.Jobs.ERagJobStatus.Queued
      ? Accepted(job)
      : Ok(job);
  }

  /// <summary>
  /// Enfileira a geracao dos embeddings pendentes — o que a CLI fazia com
  /// <c>rag-audit --repair</c>.
  ///
  /// <para>Vetorizar 9.144 chunks leva cerca de 40 minutos. Como endpoint, a chave vem de quem
  /// esta logado, em vez de exigir terminal e <c>--user</c> a mao.</para>
  /// </summary>
  /// <returns>O trabalho enfileirado, ou o que ja estava em curso.</returns>
  [HttpPost("embeddings/repair")]
  public IActionResult QueueRepair()
  {
    var job = jobs.Enqueue(new PeopleBudget.Orchestrator.RAG.Jobs.RagJob
    {
      Id = Guid.NewGuid(),
      Kind = PeopleBudget.Orchestrator.RAG.Jobs.ERagJobKind.RepairEmbeddings,
      UserIdOrEmail = CurrentUser(),
      ProjectId = RequiredProject()
    });

    return job.Status == PeopleBudget.Orchestrator.RAG.Jobs.ERagJobStatus.Queued
      ? Accepted(job)
      : Ok(job);
  }

  /// <summary>
  /// Enfileira a avaliacao da recuperacao sobre o banco de perguntas — o antigo
  /// <c>rag-eval</c>.
  ///
  /// <para>Demora minutos: cada pergunta faz busca real. E o resultado VARIA entre execucoes
  /// quando o reranker por LLM esta ativo, entao o resumo traz a comparacao com a rodada
  /// anterior em vez de um numero absoluto — duas medicoes seguidas dao valores diferentes e
  /// isso e esperado.</para>
  /// </summary>
  /// <returns>O trabalho enfileirado, ou o que ja estava em curso.</returns>
  [HttpPost("eval/queue")]
  public IActionResult QueueEval()
    => QueueJob(PeopleBudget.Orchestrator.RAG.Jobs.ERagJobKind.Evaluate);

  /// <summary>
  /// Enfileira a destilacao retroativa das memorias de execucao — o antigo
  /// <c>backfill-distill</c>.
  ///
  /// <para>Serve para execucoes concluidas ANTES de o destilador existir: sem isto, a memoria
  /// episodica so cobre o que rodou depois.</para>
  /// </summary>
  /// <returns>O trabalho enfileirado, ou o que ja estava em curso.</returns>
  [HttpPost("memories/backfill")]
  public IActionResult QueueBackfill()
    => QueueJob(PeopleBudget.Orchestrator.RAG.Jobs.ERagJobKind.BackfillMemories);

  /// <summary>
  /// Estado do provedor de LLM e da chave de embedding, SEM imprimir segredo — o antigo
  /// <c>rag-llm-audit</c>.
  ///
  /// <para>Responde a pergunta que custou horas de diagnostico nesta base: a chave existe, e
  /// utilizavel, e este host consegue decifra-la? As tres coisas sao distintas — a chave pode
  /// estar cadastrada e o host nao ter o mesmo cofre do Data Protection, e ai o sintoma e
  /// "indexa sem vetor" sem nenhum erro visivel.</para>
  ///
  /// <para>Sincrono porque e leitura barata; nao vai para a fila.</para>
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Diagnostico da conexao de embedding do usuario corrente.</returns>
  [HttpGet("diagnostics/llm")]
  public async Task<IActionResult> LlmDiagnostics(CancellationToken ct)
  {
    var usuario = CurrentUser();
    var conexao = await connectionResolver.ResolveAsync(ct);

    return Ok(new
    {
      userResolved = !string.IsNullOrWhiteSpace(usuario),
      user = usuario,
      embeddingConnectionAvailable = conexao is not null,
      embeddingModel = conexao?.EmbeddingModel,
      chatModel = conexao?.ChatModel,
      hint = conexao is null
        ? "Sem conexao de embedding utilizavel. Verifique se a chave esta cadastrada em "
          + "Configuracao pessoal e se este host compartilha o cofre do Data Protection "
          + "(DataProtection:KeysPath e SetApplicationName) com quem a cifrou."
        : null
    });
  }

  /// <summary>Andamento de um trabalho enfileirado.</summary>
  /// <param name="id">Identificador devolvido no enfileiramento.</param>
  /// <returns>O trabalho, ou 404 quando o id saiu do historico.</returns>
  [HttpGet("jobs/{id:guid}")]
  public IActionResult GetJob(Guid id)
    => jobs.Get(id) is { } job && (job.ProjectId == currentUser.ActiveProjectId || currentUser.IsGlobalAdmin && currentUser.ActiveProjectId is null)
      ? Ok(job) : NotFound();

  /// <summary>Trabalhos conhecidos, do mais recente para o mais antigo.</summary>
  /// <returns>Lista de trabalhos.</returns>
  [HttpGet("jobs")]
  public IActionResult ListJobs() => Ok(jobs.List().Where(job => job.ProjectId == currentUser.ActiveProjectId
    || currentUser.IsGlobalAdmin && currentUser.ActiveProjectId is null));

  /// <summary>
  /// Enfileira um trabalho sem parametro e escolhe o codigo de resposta pelo que aconteceu.
  ///
  /// <para><c>202</c> quando entrou na fila; <c>200</c> quando ja havia um igual em curso e a
  /// chamada devolveu aquele. A distincao importa para a tela: 202 significa "comecou agora",
  /// 200 significa "ja estava rodando, acompanhe este".</para>
  /// </summary>
  /// <param name="kind">Tipo de trabalho.</param>
  /// <returns>O trabalho enfileirado ou o que ja estava em curso.</returns>
  private IActionResult QueueJob(PeopleBudget.Orchestrator.RAG.Jobs.ERagJobKind kind)
  {
    var job = jobs.Enqueue(new PeopleBudget.Orchestrator.RAG.Jobs.RagJob
    {
      Id = Guid.NewGuid(),
      Kind = kind,
      UserIdOrEmail = CurrentUser(),
      ProjectId = RequiredProject()
    });

    return job.Status == PeopleBudget.Orchestrator.RAG.Jobs.ERagJobStatus.Queued
      ? Accepted(job)
      : Ok(job);
  }

  /// <summary>
  /// Usuario da requisicao, para o trabalho resolver a chave de embedding.
  ///
  /// <para>Le o mesmo par de claims que o pipeline da API usa para alimentar o resolvedor do
  /// OpenAI, para o comportamento nao depender de qual host atendeu.</para>
  /// </summary>
  /// <returns>Id ou e-mail do usuario, ou null quando nao ha identidade.</returns>
  private Guid RequiredProject()
    => currentUser.ActiveProjectId ?? throw new PeopleBudget.Orchestrator.Domain.Exceptions.DomainException("Selecione um projeto antes de iniciar um trabalho do RAG.");

  private string? CurrentUser()
    => User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
       ?? User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
       ?? User.FindFirst("nameid")?.Value
       ?? User.FindFirst("email")?.Value;

  /// <summary>Pastas cadastradas como fonte de indexacao.</summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Lista de fontes.</returns>
  [HttpGet("sources")]
  public async Task<IActionResult> ListSources(CancellationToken ct)
    => Ok(await reader.ListFolderSourcesAsync(ct));

  /// <summary>Saude do indice: cobertura, vetores vazios, dimensao efetiva.</summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Diagnostico do indice.</returns>
  [HttpGet("health")]
  public async Task<IActionResult> Health(CancellationToken ct)
    => Ok(await reader.GetHealthAsync(ct));
}

/// <summary>Corpo da busca lexical.</summary>
/// <param name="Query">Texto da busca.</param>
/// <param name="TopK">Quantos trechos devolver.</param>
/// <param name="Mode">Lane a filtrar; null busca em todas.</param>
public record SearchTextRequest(string Query, int TopK = 6, ERAGDocumentType? Mode = null);

/// <summary>Corpo da indexacao por caminho.</summary>
/// <param name="Path">Arquivo ou pasta.</param>
/// <param name="ProjectId">Projeto dono do conteudo.</param>
/// <param name="Category">Categoria do acervo.</param>
/// <param name="Recursive">Descer em subpastas.</param>
/// <param name="Extensions">Extensoes aceitas; vazio usa o padrao.</param>
public record IndexPathRequest(
  string Path,
  Guid ProjectId,
  string Category = "general_docs",
  bool Recursive = true,
  IReadOnlyCollection<string>? Extensions = null);
