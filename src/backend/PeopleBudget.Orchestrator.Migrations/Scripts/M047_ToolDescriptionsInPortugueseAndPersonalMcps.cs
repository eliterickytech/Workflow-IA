using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Duas correcoes de catalogo.
///
/// <para>Descricoes das tools em portugues. A tela de Tools mostra o texto gravado na colecao
/// <c>tools</c>, que nasce da descricao anunciada pelo servidor na ativacao, em ingles no
/// <c>azure-devops</c> e no <c>drawio</c>. So troca o texto que ainda e o original em ingles, para
/// nao desfazer edicao feita pelo Portal.</para>
///
/// <para>Categoria <c>Personal</c> para os MCPs que pedem token do usuario: o <c>azure-devops</c>
/// aparecia como Compartilhado, mas cada usuario chama com o proprio PAT.</para>
///
/// Idempotente.
/// </summary>
public class M047_ToolDescriptionsInPortugueseAndPersonalMcps : IMigration
{
  public string Version => "1.46.0";
  public string Name => "Tools com descricao em portugues; MCPs de token do usuario na categoria Pessoal";

  internal static readonly IReadOnlyDictionary<string, (string English, string Portuguese)> Descriptions =
    new Dictionary<string, (string English, string Portuguese)>
    {
    ["advsec_get_alert_details"] = (
      "Get detailed information about a specific Advanced Security alert.",
      "Traz os detalhes de um alerta específico do Advanced Security."),
    ["advsec_get_alerts"] = (
      "Retrieve Advanced Security alerts for a repository. Results are scoped to the specified project and repository. Branch filters (onlyDefaultBranch, ref) apply only to code, dependency, and license alerts; they are not applicable to secret alerts and are ignored by the service, so they neither include nor exclude secrets. To narrow secret alerts by confidence, pass a single 'confidenceLevels' value ('High' or 'Other'); selecting every level is treated as no confidence filter.",
      "Lista os alertas do Advanced Security de um repositório, no projeto e repositório informados. Os filtros de branch (onlyDefaultBranch, ref) valem só para alertas de código, dependência e licença; nos alertas de segredo o serviço os ignora. Para filtrar segredos por confiança, informe um único valor em confidenceLevels ('High' ou 'Other'); marcar todos os níveis equivale a não filtrar."),
    ["core_get_identity_ids"] = (
      "Retrieve Azure DevOps identity IDs for a provided search filter.",
      "Busca os ids de identidade do Azure DevOps que casam com o filtro informado."),
    ["core_list_project_teams"] = (
      "Retrieve a list of teams for an Azure DevOps project. If a project is not specified, you will be prompted to select one.",
      "Lista as equipes de um projeto do Azure DevOps. Sem projeto informado, pede para escolher um."),
    ["core_list_projects"] = (
      "Retrieve a list of projects in your Azure DevOps organization.",
      "Lista os projetos da sua organização no Azure DevOps."),
    ["get_drawio_reference"] = (
      "Returns a full draw.io diagram generation reference as Markdown. Format \"mermaid\": the header keyword and syntax hints for every Mermaid type draw.io supports, flowchart styling and the ELK layout; call it once before the first Mermaid diagram in a conversation. Format \"xml\": everything beyond the rules in the open_drawio_xml description (layers, tags, metadata and placeholders, tables, cross-functional grids, dark-mode colors, more styles and examples); only needed when a diagram uses those. A reference stays valid for the rest of the conversation.",
      "Devolve em Markdown a referência completa para gerar diagramas no draw.io. Formato \"mermaid\": a palavra-chave de cabeçalho e as dicas de sintaxe de cada tipo Mermaid aceito pelo draw.io, o estilo de fluxograma e o layout ELK; chame uma vez antes do primeiro diagrama Mermaid da conversa. Formato \"xml\": tudo que vai além das regras da descrição do open_drawio_xml (camadas, tags, metadados e marcadores, tabelas, raias, cores do modo escuro, mais estilos e exemplos); só é preciso quando o diagrama usa esses recursos. A referência vale até o fim da conversa."),
    ["pipelines_artifact"] = (
      "Retrieve and download build artifacts. Use the action parameter to specify the operation.",
      "Lista e baixa artefatos de build. Escolha a operação no parâmetro action."),
    ["pipelines_build"] = (
      "Retrieve build data for a project. Use the action parameter to specify the operation.",
      "Consulta os builds de um projeto. Escolha a operação no parâmetro action."),
    ["pipelines_build_log"] = (
      "Retrieve build log data for a project. Use the action parameter to specify the operation.",
      "Consulta os logs de build de um projeto. Escolha a operação no parâmetro action."),
    ["pipelines_definition"] = (
      "Retrieve pipeline definition data for a project. Use the action parameter to specify the operation.",
      "Consulta as definições de pipeline de um projeto. Escolha a operação no parâmetro action."),
    ["pipelines_run"] = (
      "Retrieve pipeline run data for a project. Use the action parameter to specify the operation.",
      "Consulta as execuções de pipeline de um projeto. Escolha a operação no parâmetro action."),
    ["pipelines_write"] = (
      "Write operations for pipelines and builds. Use the action parameter to specify the operation.",
      "Operações de escrita em pipelines e builds. Escolha a operação no parâmetro action."),
    ["repo_branch"] = (
      "Retrieve branch data for a repository. Use the action parameter to specify the operation.",
      "Consulta as branches de um repositório. Escolha a operação no parâmetro action."),
    ["repo_create_branch"] = (
      "Create a new branch in the repository.",
      "Cria uma branch nova no repositório."),
    ["repo_file"] = (
      "Retrieve file data from a repository. Use the action parameter to specify the operation.",
      "Lê arquivos e pastas de um repositório. Escolha a operação no parâmetro action."),
    ["repo_pull_request"] = (
      "Retrieve pull request data. Use the action parameter to specify the operation.",
      "Consulta pull requests. Escolha a operação no parâmetro action."),
    ["repo_pull_request_thread"] = (
      "Retrieve pull request thread and comment data. Use the action parameter to specify the operation.",
      "Consulta as threads e os comentários de um pull request. Escolha a operação no parâmetro action."),
    ["repo_pull_request_thread_write"] = (
      "Write operations for pull request comment threads. Use the action parameter to specify the operation.",
      "Operações de escrita nas threads de comentário de um pull request. Escolha a operação no parâmetro action."),
    ["repo_pull_request_write"] = (
      "Write operations for pull requests. Use the action parameter to specify the operation.",
      "Operações de escrita em pull requests. Escolha a operação no parâmetro action."),
    ["repo_repository"] = (
      "Retrieve repository data for an organization or project. Use the action parameter to specify the operation.",
      "Consulta os repositórios de uma organização ou projeto. Escolha a operação no parâmetro action."),
    ["repo_search_commits"] = (
      "Search commits with filtering by text, author, date range, and more.",
      "Busca commits filtrando por texto, autor, período e outros critérios."),
    ["search_code"] = (
      "Search Azure DevOps Repositories for a given search text",
      "Busca um texto no código dos repositórios do Azure DevOps."),
    ["search_wiki"] = (
      "Search Azure DevOps Wiki for a given search text",
      "Busca um texto na wiki do Azure DevOps."),
    ["search_workitem"] = (
      "Get Azure DevOps Work Item search results for a given search text",
      "Busca work items do Azure DevOps pelo texto informado."),
    ["testplan"] = (
      "Retrieve paginated test plan, suite, and case data for a project. Use the action parameter to specify the operation. When a response includes a continuationToken, pass it back with the same action and query parameters to fetch the next batch; null token indicates the last batch.",
      "Consulta planos, suítes e casos de teste de um projeto, paginados. Escolha a operação no parâmetro action. Quando a resposta trouxer continuationToken, repita a chamada com a mesma action e os mesmos filtros passando o token para buscar o próximo lote; token nulo indica o último lote."),
    ["testplan_show_test_results_from_build_id"] = (
      "Gets a list of test results for a given project and build ID. Can filter by test outcome (e.g. Failed, Passed, Aborted). Returns test case titles, error messages, stack traces, and outcomes. Efficiently handles builds with large numbers of test runs.",
      "Lista os resultados de teste de um build pelo projeto e id do build, com filtro opcional por resultado (ex.: Failed, Passed, Aborted). Traz título do caso, mensagem de erro, stack trace e resultado, e aguenta builds com muitas execuções de teste."),
    ["testplan_test_case_write"] = (
      "Write operations for test cases. Use the action parameter to specify the operation.",
      "Operações de escrita em casos de teste. Escolha a operação no parâmetro action."),
    ["testplan_test_plan_write"] = (
      "Write operations for test plans. Use the action parameter to specify the operation.",
      "Operações de escrita em planos de teste. Escolha a operação no parâmetro action."),
    ["testplan_test_suite_write"] = (
      "Write operations for test suites. Use the action parameter to specify the operation.",
      "Operações de escrita em suítes de teste. Escolha a operação no parâmetro action."),
    ["wiki"] = (
      "Retrieve wiki data for an organization or project. Use the action parameter to specify the operation.",
      "Consulta wikis e páginas de uma organização ou projeto. Escolha a operação no parâmetro action."),
    ["wiki_upsert_page"] = (
      "Create or update a wiki page with content.",
      "Cria ou atualiza uma página da wiki com o conteúdo informado."),
    ["wit_backlog"] = (
      "Retrieve backlog data for a project and team. Use the action parameter to specify the operation.",
      "Consulta o backlog de um projeto e equipe. Escolha a operação no parâmetro action."),
    ["wit_query"] = (
      "Retrieve work item query data for a project. Use the action parameter to specify the operation.",
      "Consulta e executa queries de work items de um projeto. Escolha a operação no parâmetro action."),
    ["wit_work_item"] = (
      "Retrieve work item data for a project. Use the action parameter to specify the operation.",
      "Consulta work items de um projeto. Escolha a operação no parâmetro action."),
    ["wit_work_item_attachment"] = (
      "Download a work item attachment by its ID. By default returns the content as a base64-encoded resource. If savePath is provided, saves the file locally to that directory and returns the file path instead. Useful for viewing images (e.g. screenshots) or other files attached to work items such as bugs. If a project is not specified, you will be prompted to select one.",
      "Baixa um anexo de work item pelo id. Por padrão devolve o conteúdo em base64; com savePath, grava o arquivo nessa pasta e devolve o caminho. Útil para ver imagens (ex.: prints) e outros arquivos anexados a work items, como bugs. Sem projeto informado, pede para escolher um."),
    ["wit_work_item_comment_write"] = (
      "Write operations for work item comments. Use the action parameter to specify the operation.",
      "Operações de escrita nos comentários de work items. Escolha a operação no parâmetro action."),
    ["wit_work_item_link_write"] = (
      "Write operations for work item links. Use the action parameter to specify the operation.",
      "Operações de escrita nos vínculos entre work items. Escolha a operação no parâmetro action."),
    ["wit_work_item_write"] = (
      "Write operations for work items. Use the action parameter to specify the operation.",
      "Operações de escrita em work items. Escolha a operação no parâmetro action."),
    ["work"] = (
      "Retrieve work-related data for a project or team. Use the action parameter to specify the operation.",
      "Consulta dados de trabalho de um projeto ou equipe. Escolha a operação no parâmetro action."),
    ["work_capacity_write"] = (
      "Update the team capacity of a team member for a specific iteration in a project.",
      "Atualiza a capacidade de um membro da equipe numa iteração do projeto."),
    ["work_iteration_write"] = (
      "Create or assign iterations in an Azure DevOps project. Use the action parameter to specify the operation.",
      "Cria ou atribui iterações num projeto do Azure DevOps. Escolha a operação no parâmetro action."),
    };

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var tools = context.Database.GetCollection<BsonDocument>("tools");
    var translated = 0L;
    foreach (var (name, (english, portuguese)) in Descriptions)
    {
      var result = await tools.UpdateManyAsync(
        Builders<BsonDocument>.Filter.And(
          Builders<BsonDocument>.Filter.Eq("name", name),
          Builders<BsonDocument>.Filter.Eq("content", english)),
        Builders<BsonDocument>.Update.Set("content", portuguese).Set("updatedAt", DateTime.UtcNow));
      translated += result.ModifiedCount;
    }
    Console.WriteLine($"  [OK] {translated} descricao(oes) de tool traduzida(s).");

    var servers = context.Database.GetCollection<BsonDocument>("mcp_servers");
    var personal = await servers.UpdateManyAsync(
      Builders<BsonDocument>.Filter.And(
        Builders<BsonDocument>.Filter.Eq("auth.mode", "UserToken"),
        Builders<BsonDocument>.Filter.Ne("category", "Personal")),
      Builders<BsonDocument>.Update.Set("category", "Personal").Set("updatedAt", DateTime.UtcNow));
    Console.WriteLine($"  [OK] {personal.ModifiedCount} MCP(s) de token do usuario na categoria Pessoal.");
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var tools = context.Database.GetCollection<BsonDocument>("tools");
    foreach (var (name, (english, portuguese)) in Descriptions)
      await tools.UpdateManyAsync(
        Builders<BsonDocument>.Filter.And(
          Builders<BsonDocument>.Filter.Eq("name", name),
          Builders<BsonDocument>.Filter.Eq("content", portuguese)),
        Builders<BsonDocument>.Update.Set("content", english));

    Console.WriteLine("  [OK] descricoes voltaram ao original; a categoria Pessoal fica (sem registro da anterior).");
  }
}
