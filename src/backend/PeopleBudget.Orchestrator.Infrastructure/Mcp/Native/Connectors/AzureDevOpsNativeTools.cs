using System.Text.Json;
using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native.Connectors;

/// <summary>Azure DevOps REST 7.1, executado pelo MAF/gateway sem servidor Node.</summary>
public sealed class AzureDevOpsNativeTools(NativeConnectorServices services) : NativeConnectorToolSet("azure-devops")
{
  private IReadOnlyList<NativeMcpTool>? _tools;
  public override IReadOnlyList<NativeMcpTool> Tools => _tools ??= CreateCatalog();
  public static IReadOnlyList<NativeMcpTool> CreateCatalog() => Definitions.Select(d =>
    new NativeMcpTool(d.Key, "Azure DevOps: " + d.Value.Description, Schema(d.Value.Actions), ["repository:azuredevops"], "azure-devops")).ToArray();

  internal static readonly IReadOnlyDictionary<string, (string Description, string[] Actions)> Definitions =
    new Dictionary<string, (string, string[])>
    {
      ["core_list_projects"] = ("Lista projetos acessiveis.", []),
      ["core_list_project_teams"] = ("Lista equipes do projeto.", []),
      ["core_get_identity_ids"] = ("Busca identidades por texto.", []),
      ["repo_repository"] = ("Consulta repositorio por nome/ID ou lista repositorios.", ["get", "list"]),
      ["repo_pull_request"] = ("Consulta ou lista PRs, incluindo branches de origem e destino.", ["get", "list", "list_by_commits"]),
      ["repo_pull_request_thread"] = ("Lista discussoes e comentarios de um PR.", ["list", "list_comments"]),
      ["repo_branch"] = ("Consulta ou lista branches.", ["get", "list", "list_mine"]),
      ["repo_file"] = ("Le arquivo ou lista diretorio no repositorio.", ["get_content", "list_directory"]),
      ["repo_search_commits"] = ("Pesquisa commits no repositorio.", []),
      ["repo_pull_request_write"] = ("Cria/atualiza PR ou seus revisores. Preserva a descricao integral.", ["create", "update", "update_reviewers", "vote"]),
      ["repo_pull_request_thread_write"] = ("Cria/responde/atualiza discussoes de PR.", ["create", "reply", "update", "update_status"]),
      ["repo_create_branch"] = ("Cria branch a partir de commit ou branch explicitamente informada.", []),
      ["repo_create_pull_request"] = ("Compatibilidade: cria PR com o template integral.", []),
      ["repo_list_pull_requests_by_repo"] = ("Compatibilidade: lista PRs de um repositorio.", []),
      ["wit_work_item"] = ("Consulta itens, tipos, comentarios e revisoes.", ["get", "get_batch", "list_comments", "list_updates", "list_revisions", "get_type", "my", "list_for_iteration"]),
      ["wit_query"] = ("Executa WIQL ou consulta salva.", ["get", "run", "list", "query_by_wiql", "query_by_id", "wiql", "get_results"]),
      ["wit_backlog"] = ("Consulta/reordena backlogs de uma equipe.", ["list", "get_work_items", "list_work_items", "reorder"]),
      ["wit_work_item_write"] = ("Cria ou atualiza work item por JSON Patch.", ["create", "update", "update_batch", "add_child"]),
      ["wit_work_item_comment_write"] = ("Cria ou atualiza comentario de work item.", ["create", "add", "update"]),
      ["wit_work_item_link_write"] = ("Adiciona ou remove uma relacao de work item.", ["add", "remove", "link", "unlink", "link_to_pull_request", "add_artifact_link"]),
      ["wit_work_item_attachment"] = ("Consulta ou envia anexo de work item.", ["get", "upload"]),
      ["pipelines_build"] = ("Consulta/lista builds e alteracoes.", ["get", "list", "get_changes", "get_timeline", "get_status"]),
      ["pipelines_build_log"] = ("Lista ou le logs de build.", ["list", "get", "get_content"]),
      ["pipelines_definition"] = ("Consulta/lista definicoes de build.", ["get", "list", "list_revisions"]),
      ["pipelines_run"] = ("Consulta/lista execucoes de pipeline.", ["get", "list"]),
      ["pipelines_artifact"] = ("Consulta/lista artefatos de build, incluindo URLs de download.", ["get", "list", "download"]),
      ["pipelines_write"] = ("Dispara pipeline ou build e atualiza build.", ["run", "queue_build", "update_build"]),
      ["work"] = ("Consulta iteracoes, configuracao e capacidade.", ["list_iterations", "list_team_iterations", "get_team_settings", "get_team_capacity", "get_iteration_capacities"]),
      ["work_iteration_write"] = ("Cria iteracao ou atribui iteracao existente a equipe.", ["create", "assign"]),
      ["work_capacity_write"] = ("Atualiza capacidade de um integrante.", ["update"]),
      ["wiki"] = ("Lista wikis ou le uma pagina.", ["list", "get", "get_page", "list_wikis", "get_wiki", "list_pages", "get_page_content"]),
      ["wiki_upsert_page"] = ("Cria/atualiza pagina wiki; atualizacao exige ETag explicito.", []),
      ["testplan"] = ("Lista planos, suites ou casos de teste.", ["list_plans", "list_suites", "list_cases"]),
      ["testplan_test_plan_write"] = ("Cria plano de teste.", ["create"]),
      ["testplan_test_suite_write"] = ("Cria suite ou adiciona casos.", ["create", "add_test_cases"]),
      ["testplan_test_case_write"] = ("Cria caso de teste ou atualiza passos.", ["create", "update_steps"]),
      ["testplan_show_test_results_from_build_id"] = ("Lista runs e resultados dos testes de um build.", []),
      ["search_code"] = ("Pesquisa codigo no projeto.", []),
      ["search_wiki"] = ("Pesquisa paginas wiki no projeto.", []),
      ["search_workitem"] = ("Pesquisa work items no projeto.", []),
      ["advsec_get_alerts"] = ("Lista alertas Advanced Security.", []),
      ["advsec_get_alert_details"] = ("Consulta um alerta Advanced Security.", []),
    };

  private static string Schema(string[] actions)
  {
    var props = new JsonObject();
    foreach (var name in new[] { "project", "repositoryId", "repositoryNameOrId", "repository", "repoName", "pullRequestId", "threadId", "commentId", "reviewerId", "branchName", "sourceBranchName", "sourceCommitId", "sourceRefName", "targetRefName", "title", "description", "status", "path", "version", "versionType", "searchText", "filter", "team", "iterationId", "teamMemberId", "workItemId", "id", "type", "workItemType", "query", "queryId", "wiql", "backlogId", "fileName", "contentBase64", "attachmentId", "buildId", "buildid", "logId", "definitionId", "pipelineId", "runId", "artifactName", "wikiIdentifier", "wikiId", "name", "content", "etag", "planId", "suiteId", "parentSuiteId", "alertId", "relationType", "targetUrl", "relationIndex", "steps", "iteration", "startDate", "endDate", "expand", "searchFilter", "filterValue", "filterContains", "continuationToken", "parentId", "text", "reviewerAction" })
      props[name] = new JsonObject { ["description"] = name };
    foreach (var name in new[] { "top", "skip", "priority" }) props[name] = new JsonObject { ["type"] = "integer" };
    foreach (var name in new[] { "isDraft", "includeContent", "mine" }) props[name] = new JsonObject { ["type"] = "boolean" };
    foreach (var name in new[] { "vote", "reviewerIds", "reviewers", "ids", "commitIds", "fields", "patch", "body", "iterations", "activities", "daysOff", "testCases", "outcomes", "filters", "parameters", "resources", "completionOptions", "autoCompleteSetBy" })
      props[name] = new JsonObject { ["description"] = "Estrutura JSON conforme a API REST Azure DevOps 7.1." };
    var root = new JsonObject { ["type"] = "object", ["properties"] = props };
    if (actions.Length > 0)
    {
      props["action"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(actions.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()) };
      root["required"] = new JsonArray("action");
    }
    return root.ToJsonString();
  }

  public override async Task<string> InvokeAsync(string toolName, IReadOnlyDictionary<string, object> arguments, CancellationToken ct = default)
  {
    if (!Handles(toolName)) throw new ArgumentException("Ferramenta Azure DevOps desconhecida.");
    var a = Arguments(arguments);
    var session = await services.OpenAsync(Key, ct);
    var configuration = (await services.Settings.GetByProjectAsync(session.ProjectId, ct))?.DevOps
      ?? throw new DomainException("Cadastre organizacao e projeto Azure DevOps nas configuracoes do projeto.");
    var org = Organization(configuration.Organization);
    var configuredProject = configuration.Project;
    if (string.IsNullOrWhiteSpace(configuredProject)) throw new DomainException("Projeto Azure DevOps nao cadastrado.");
    var requestedProject = Text(a, "project");
    if (requestedProject is not null && !string.Equals(requestedProject, configuredProject, StringComparison.OrdinalIgnoreCase))
      throw new DomainException("O projeto Azure DevOps informado difere do projeto ativo.");
    var root = $"https://dev.azure.com/{E(org)}/{E(configuredProject)}";
    var orgRoot = $"https://dev.azure.com/{E(org)}";
    var action = Text(a, "action") ?? "get";
    var definition = Definitions[toolName];
    if (definition.Actions.Length > 0 && !definition.Actions.Contains(action))
      throw new DomainException($"Acao '{action}' invalida para {toolName}. Use: {string.Join(", ", definition.Actions)}.");
    action = action switch { "get_status" => "get", "get_content" when toolName == "pipelines_build_log" => "get", "wiql" => "query_by_wiql", "get_results" => "query_by_id", "list_work_items" => "get_work_items", "add" when toolName == "wit_work_item_comment_write" => "create", "link" => "add", "unlink" => "remove", "list_wikis" => "list", "get_page_content" => "get_page", _ => action };
    var method = HttpMethod.Get;
    var route = string.Empty;
    var query = new Dictionary<string, string> { ["api-version"] = "7.1" };
    JsonNode? payload = null;
    var contentType = "application/json";
    byte[]? bytes = null;
    var headers = new Dictionary<string, string>();
    string Repo() => "/_apis/git/repositories/" + Id(a, "repositoryId", "repositoryNameOrId", "repository", "repoName");
    string Pr() => Repo() + "/pullrequests/" + Id(a, "pullRequestId");
    string Team() => "/" + Id(a, "team") + "/_apis/work/teamsettings";
    void Q(string target, params string[] names)
    {
      foreach (var n in names) if (a[n] is JsonValue v) { query[target] = v.ToString(); return; }
    }
    void Paging() { Q("$top", "top"); Q("$skip", "skip"); }
    switch (toolName)
    {
      case "core_list_projects": root = orgRoot; route = "/_apis/projects"; Paging(); break;
      case "core_list_project_teams": root = orgRoot; route = "/_apis/projects/" + E(configuredProject) + "/teams"; Paging(); Q("$mine", "mine"); break;
      case "core_get_identity_ids":
        root = $"https://vssps.dev.azure.com/{E(org)}"; route = "/_apis/identities";
        query["searchFilter"] = Text(a, "searchFilter") ?? "General";
        query["filterValue"] = Required(a, "filterValue", "searchText"); query["queryMembership"] = "None"; break;
      case "repo_repository": route = "/_apis/git/repositories" + (action == "get" ? "/" + Id(a, "repositoryNameOrId", "repositoryId", "repoName", "repository") : ""); break;
      case "repo_pull_request":
      case "repo_list_pull_requests_by_repo":
        if (action == "list_by_commits")
        {
          route = Repo() + "/pullrequestquery"; method = HttpMethod.Post;
          payload = new JsonObject { ["queries"] = new JsonArray(new JsonObject { ["type"] = "commit", ["items"] = Copy(a, "commitIds") ?? throw new DomainException("Informe commitIds.") }) }; break;
        }
        route = Repo() + "/pullrequests" + (toolName == "repo_pull_request" && action == "get" ? "/" + Id(a, "pullRequestId") : "");
        Q("searchCriteria.status", "status"); Q("searchCriteria.sourceRefName", "sourceRefName"); Q("searchCriteria.targetRefName", "targetRefName"); Paging(); break;
      case "repo_pull_request_thread": route = Pr() + "/threads" + (action == "list_comments" ? "/" + Id(a, "threadId") + "/comments" : ""); break;
      case "repo_branch":
        route = Repo() + "/refs"; query["filter"] = action == "get" ? "heads/" + Required(a, "branchName").Replace("refs/heads/", "") : Text(a, "filter") ?? "heads/";
        if (action == "list_mine") query["includeMyBranches"] = "true";
        Q("filterContains", "filterContains", "searchText"); Q("$top", "top"); Q("continuationToken", "continuationToken"); break;
      case "repo_file":
        route = Repo() + "/items"; query["path"] = Text(a, "path") ?? "/";
        query["includeContent"] = (action == "get_content").ToString().ToLowerInvariant();
        if (action == "list_directory") query["recursionLevel"] = "OneLevel";
        Q("versionDescriptor.version", "version"); Q("versionDescriptor.versionType", "versionType"); break;
      case "repo_search_commits": route = Repo() + "/commits"; Q("searchCriteria.$top", "top"); Q("searchCriteria.$skip", "skip"); Q("searchCriteria.itemVersion.version", "branchName"); Q("searchCriteria.comment", "searchText"); break;
      case "repo_pull_request_write":
      case "repo_create_pull_request":
        if (toolName == "repo_create_pull_request") action = "create";
        if (action == "create")
        {
          route = Repo() + "/pullrequests"; method = HttpMethod.Post;
          payload = new JsonObject { ["sourceRefName"] = Ref(Required(a, "sourceRefName")), ["targetRefName"] = Ref(Required(a, "targetRefName")),
            ["title"] = Required(a, "title"), ["description"] = Required(a, "description"), ["isDraft"] = Copy(a, "isDraft") ?? JsonValue.Create(false) };
          if (a["reviewers"] is not null) payload["reviewers"] = Copy(a, "reviewers");
        }
        else if (action == "update_reviewers")
        {
          if (a["reviewerIds"] is JsonArray ids)
          {
            var reviewerAction = Required(a, "reviewerAction");
            if (reviewerAction is not ("add" or "remove")) throw new DomainException("reviewerAction deve ser add ou remove.");
            var reviewerResults = new JsonArray();
            foreach (var reviewer in ids)
              reviewerResults.Add(JsonNode.Parse(await services.SendAsync(session, reviewerAction == "add" ? HttpMethod.Put : HttpMethod.Delete,
                root + Pr() + "/reviewers/" + E(reviewer!.ToString()) + "?api-version=7.1",
                reviewerAction == "add" ? new JsonObject { ["id"] = reviewer.ToString() } : null, ct, "Basic")));
            return reviewerResults.ToJsonString();
          }
          route = Pr() + "/reviewers"; method = HttpMethod.Put; payload = Copy(a, "reviewers") ?? throw new DomainException("Informe reviewers ou reviewerIds/reviewerAction.");
        }
        else if (action == "vote")
        {
          var reviewer = Text(a, "reviewerId");
          if (reviewer is null)
          {
            var identity = JsonNode.Parse(await services.SendAsync(session, HttpMethod.Get, orgRoot + "/_apis/connectionData?api-version=7.1-preview.1", null, ct, "Basic"));
            reviewer = identity?["authenticatedUser"]?["id"]?.ToString() ?? throw new DomainException("Nao foi possivel identificar o revisor autenticado.");
          }
          var vote = Text(a, "vote") switch { "Approved" => 10, "ApprovedWithSuggestions" => 5, "NoVote" => 0, "WaitingForAuthor" => -5, "Rejected" => -10, _ => a["vote"]?.GetValue<int>() ?? throw new DomainException("Informe vote.") };
          route = Pr() + "/reviewers/" + E(reviewer); method = HttpMethod.Put; payload = new JsonObject { ["vote"] = vote };
        }
        else { route = Pr(); method = HttpMethod.Patch; payload = Select(a, "title", "description", "status", "isDraft", "completionOptions", "autoCompleteSetBy"); }
        break;
      case "repo_pull_request_thread_write":
        route = Pr() + "/threads"; method = action == "create" || action == "reply" ? HttpMethod.Post : HttpMethod.Patch;
        if (action != "create") route += "/" + Id(a, "threadId");
        if (action is "reply" or "update") route += "/comments" + (action == "update" ? "/" + Id(a, "commentId") : "");
        payload = action == "create" ? new JsonObject { ["comments"] = new JsonArray(new JsonObject { ["parentCommentId"] = 0, ["content"] = Required(a, "content"), ["commentType"] = 1 }), ["status"] = Copy(a, "status") ?? JsonValue.Create(1) }
          : Select(a, action == "update_status" ? "status" : "content"); break;
      case "repo_create_branch":
        var source = Text(a, "sourceCommitId");
        if (source is null)
        {
          var branch = Required(a, "sourceBranchName");
          var found = JsonNode.Parse(await services.SendAsync(session, HttpMethod.Get, root + Repo() + "/refs?filter=" + E("heads/" + branch.Replace("refs/heads/", "")) + "&api-version=7.1", null, ct, "Basic"));
          source = found?["value"]?.AsArray().FirstOrDefault(x => x?["name"]?.ToString() == Ref(branch))?["objectId"]?.ToString()
            ?? throw new DomainException("Branch de origem nao encontrada.");
        }
        route = Repo() + "/refs"; method = HttpMethod.Post;
        payload = new JsonArray(new JsonObject { ["name"] = Ref(Required(a, "branchName")), ["oldObjectId"] = new string('0', 40), ["newObjectId"] = source }); break;
      case "wit_work_item":
        if (action is "my" or "list_for_iteration")
        {
          route = "/_apis/wit/wiql"; method = HttpMethod.Post;
          var predicate = action == "my" ? "[System.AssignedTo] = @Me" : "[System.IterationPath] = '" + Required(a, "iteration").Replace("'", "''") + "'";
          payload = new JsonObject { ["query"] = "SELECT [System.Id], [System.Title], [System.State] FROM WorkItems WHERE [System.TeamProject] = @project AND " + predicate }; break;
        }
        route = action switch
        {
          "get_type" => "/_apis/wit/workitemtypes/" + Id(a, "type", "workItemType"),
          "get_batch" => "/_apis/wit/workitemsbatch",
          "list_comments" => "/_apis/wit/workitems/" + Id(a, "workItemId", "id") + "/comments",
          "list_updates" => "/_apis/wit/workitems/" + Id(a, "workItemId", "id") + "/updates",
          "list_revisions" => "/_apis/wit/workitems/" + Id(a, "workItemId", "id") + "/revisions",
          _ => "/_apis/wit/workitems/" + Id(a, "workItemId", "id")
        };
        if (action == "get_batch") { method = HttpMethod.Post; payload = Select(a, "ids", "fields"); }
        if (action == "get") query["$expand"] = Text(a, "expand") ?? "All";
        if (action == "list_comments") query["api-version"] = "7.1-preview.4"; break;
      case "wit_query":
        route = "/_apis/wit/" + (action == "list" ? "queries" : action == "get" ? "queries/" + Id(a, "queryId", "id") : "wiql");
        if (action is "run" or "query_by_wiql") { method = HttpMethod.Post; payload = new JsonObject { ["query"] = Required(a, "wiql", "query") }; }
        if (action == "query_by_id") route += "/" + Id(a, "queryId", "id"); break;
      case "wit_backlog": route = "/" + Id(a, "team") + "/_apis/work/backlogs" + (action is "get_work_items" or "reorder" ? "/" + Id(a, "backlogId") + "/workItems" : "");
        if (action == "reorder") { method = HttpMethod.Patch; payload = Copy(a, "body") ?? throw new DomainException("Informe body com ids, previousId, nextId e parentId."); } break;
      case "wit_work_item_write":
      case "testplan_test_case_write":
        if (action == "update_batch") { route = "/_apis/wit/$batch"; method = HttpMethod.Post; payload = Copy(a, "body") ?? throw new DomainException("Informe body com os requests do lote."); break; }
        var create = action is "create" or "add_child"; method = create ? HttpMethod.Post : HttpMethod.Patch;
        route = "/_apis/wit/workitems/" + (create ? "$" + E(toolName == "testplan_test_case_write" ? "Test Case" : Required(a, "workItemType", "type")) : Id(a, "workItemId", "id"));
        payload = Copy(a, "patch") ?? FieldPatch(a, toolName == "testplan_test_case_write"); contentType = "application/json-patch+json";
        if (action == "add_child") payload.AsArray().Add(new JsonObject { ["op"] = "add", ["path"] = "/relations/-", ["value"] = new JsonObject { ["rel"] = "System.LinkTypes.Hierarchy-Reverse", ["url"] = root + "/_apis/wit/workitems/" + Id(a, "parentId") } }); break;
      case "wit_work_item_comment_write":
        route = "/_apis/wit/workitems/" + Id(a, "workItemId", "id") + "/comments" + (action == "update" ? "/" + Id(a, "commentId") : "");
        method = action == "create" ? HttpMethod.Post : HttpMethod.Patch; payload = new JsonObject { ["text"] = Required(a, "content", "text") }; query["api-version"] = "7.1-preview.4"; break;
      case "wit_work_item_link_write":
        route = "/_apis/wit/workitems/" + Id(a, "workItemId", "id"); method = HttpMethod.Patch; contentType = "application/json-patch+json";
        payload = action != "remove" ? new JsonArray(new JsonObject { ["op"] = "add", ["path"] = "/relations/-", ["value"] = new JsonObject { ["rel"] = action is "link_to_pull_request" or "add_artifact_link" ? "ArtifactLink" : Required(a, "relationType"), ["url"] = Required(a, "targetUrl") } })
          : new JsonArray(new JsonObject { ["op"] = "remove", ["path"] = "/relations/" + Id(a, "relationIndex") }); break;
      case "wit_work_item_attachment":
        route = "/_apis/wit/attachments";
        if (action == "get") route += "/" + Id(a, "attachmentId");
        else { method = HttpMethod.Post; query["fileName"] = Required(a, "fileName"); bytes = Convert.FromBase64String(Required(a, "contentBase64")); contentType = "application/octet-stream"; }
        break;
      case "pipelines_build":
        route = "/_apis/build/builds" + (action != "list" ? "/" + Id(a, "buildId", "buildid") : "") + (action == "get_changes" ? "/changes" : action == "get_timeline" ? "/timeline" : "");
        Q("definitions", "definitionId"); Q("branchName", "branchName"); Q("statusFilter", "status"); Paging(); break;
      case "pipelines_build_log": route = "/_apis/build/builds/" + Id(a, "buildId", "buildid") + "/logs" + (action == "get" ? "/" + Id(a, "logId") : ""); break;
      case "pipelines_definition": route = "/_apis/build/definitions" + (action is "get" or "list_revisions" ? "/" + Id(a, "definitionId") : "") + (action == "list_revisions" ? "/revisions" : ""); Q("name", "name"); Paging(); break;
      case "pipelines_run": route = "/_apis/pipelines/" + Id(a, "pipelineId") + "/runs" + (action == "get" ? "/" + Id(a, "runId") : ""); break;
      case "pipelines_artifact": route = "/_apis/build/builds/" + Id(a, "buildId", "buildid") + "/artifacts"; Q("artifactName", "artifactName"); break;
      case "pipelines_write":
        method = action == "update_build" ? HttpMethod.Patch : HttpMethod.Post;
        route = action == "run" ? "/_apis/pipelines/" + Id(a, "pipelineId") + "/runs" : "/_apis/build/builds" + (action == "update_build" ? "/" + Id(a, "buildId", "buildid") : "");
        payload = Copy(a, "body") ?? (action == "run" ? Select(a, "resources", "parameters") : new JsonObject { ["definition"] = new JsonObject { ["id"] = Copy(a, "definitionId") }, ["sourceBranch"] = Copy(a, "sourceRefName"), ["status"] = Copy(a, "status") }); break;
      case "work":
        route = action switch {
          "list_iterations" => "/_apis/wit/classificationnodes/iterations",
          "list_team_iterations" => Team() + "/iterations",
          "get_team_capacity" => Team() + "/iterations/" + Id(a, "iterationId") + "/capacities",
          "get_iteration_capacities" => "/_apis/work/iterations/" + Id(a, "iterationId") + "/iterationcapacities",
          _ => Team() };
        if (action == "list_iterations") query["$depth"] = "10"; break;
      case "work_iteration_write":
        method = HttpMethod.Post; route = action == "create" ? "/_apis/wit/classificationnodes/iterations" : Team() + "/iterations";
        payload = Copy(a, "body") ?? (action == "create" ? new JsonObject { ["name"] = Required(a, "name") } : new JsonObject { ["id"] = Required(a, "iterationId") }); break;
      case "work_capacity_write": method = HttpMethod.Patch; route = Team() + "/iterations/" + Id(a, "iterationId") + "/capacities/" + Id(a, "teamMemberId"); payload = Select(a, "activities", "daysOff"); break;
      case "wiki":
        route = "/_apis/wiki/wikis" + (action == "list" ? "" : "/" + Id(a, "wikiIdentifier", "wikiId") + (action == "get_wiki" ? "" : "/pages"));
        if (action is not ("list" or "get_wiki")) { query["path"] = Text(a, "path") ?? "/"; query["includeContent"] = (action != "list_pages").ToString().ToLowerInvariant(); if (action == "list_pages") query["recursionLevel"] = "Full"; } break;
      case "wiki_upsert_page":
        route = "/_apis/wiki/wikis/" + Id(a, "wikiIdentifier", "wikiId") + "/pages"; method = HttpMethod.Put;
        query["path"] = Required(a, "path"); payload = new JsonObject { ["content"] = Required(a, "content") };
        if (Text(a, "etag") is { } etag) headers["If-Match"] = etag; break;
      case "testplan":
        route = "/_apis/testplan/plans" + (action == "list_plans" ? "" : "/" + Id(a, "planId") + "/suites" + (action == "list_cases" ? "/" + Id(a, "suiteId") + "/TestCase" : ""));
        Q("continuationToken", "continuationToken"); break;
      case "testplan_test_plan_write": route = "/_apis/testplan/plans"; method = HttpMethod.Post; payload = Copy(a, "body") ?? Select(a, "name", "iteration", "description", "startDate", "endDate"); break;
      case "testplan_test_suite_write":
        route = "/_apis/testplan/plans/" + Id(a, "planId") + "/suites" + (action == "add_test_cases" ? "/" + Id(a, "suiteId") + "/TestCase" : "");
        method = HttpMethod.Post; payload = Copy(a, "body") ?? (action == "add_test_cases" ? Copy(a, "testCases") ?? throw new DomainException("Informe testCases.") : new JsonObject { ["name"] = Required(a, "name"), ["suiteType"] = "StaticTestSuite", ["parentSuite"] = new JsonObject { ["id"] = Copy(a, "parentSuiteId") } }); break;
      case "testplan_show_test_results_from_build_id":
        var runs = JsonNode.Parse(await services.SendAsync(session, HttpMethod.Get, root + "/_apis/test/runs?buildIds=" + Id(a, "buildId", "buildid") + "&api-version=7.1", null, ct, "Basic"));
        var results = new JsonArray();
        foreach (var run in runs?["value"]?.AsArray() ?? [])
        {
          var runResults = await services.SendAsync(session, HttpMethod.Get, root + "/_apis/test/runs/" + E(run!["id"]!.ToString()) + "/results?api-version=7.1", null, ct, "Basic");
          results.Add(new JsonObject { ["run"] = run?.DeepClone(), ["results"] = JsonNode.Parse(runResults) });
        }
        return results.ToJsonString();
      case "search_code": case "search_wiki": case "search_workitem":
        root = $"https://almsearch.dev.azure.com/{E(org)}/{E(configuredProject)}";
        route = "/_apis/search/" + (toolName == "search_code" ? "codesearchresults" : toolName == "search_wiki" ? "wikisearchresults" : "workitemsearchresults");
        method = HttpMethod.Post; query["api-version"] = "7.1-preview.1";
        var filters = Copy(a, "filters")?.AsObject() ?? [];
        filters["Project"] = new JsonArray(configuredProject);
        payload = new JsonObject { ["searchText"] = Required(a, "searchText"), ["$top"] = Copy(a, "top") ?? JsonValue.Create(25), ["$skip"] = Copy(a, "skip") ?? JsonValue.Create(0), ["filters"] = filters }; break;
      case "advsec_get_alerts": case "advsec_get_alert_details":
        root = $"https://advsec.dev.azure.com/{E(org)}/{E(configuredProject)}";
        route = Repo() + "/alerts" + (toolName == "advsec_get_alert_details" ? "/" + Id(a, "alertId") : ""); query["api-version"] = "7.2-preview.1"; Paging(); break;
      default: throw new DomainException("Operacao Azure DevOps nao implementada.");
    }
    var url = root + route + "?" + string.Join("&", query.Select(p => E(p.Key) + "=" + E(p.Value)));
    return await services.SendAsync(session, method, url, payload, ct, "Basic", headers, contentType, bytes);
  }

  internal static string Organization(string? configured)
  {
    if (string.IsNullOrWhiteSpace(configured)) throw new DomainException("Organizacao Azure DevOps nao cadastrada.");
    var value = configured.Trim().TrimEnd('/');
    if (Uri.TryCreate(value, UriKind.Absolute, out var uri))
    {
      if (uri.Scheme != "https" || uri.Host != "dev.azure.com" || uri.AbsolutePath.Trim('/').Contains('/'))
        throw new DomainException("Use o nome da organizacao ou https://dev.azure.com/<organizacao>.");
      value = uri.AbsolutePath.Trim('/');
    }
    if (value.Length == 0 || value.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-')) throw new DomainException("Organizacao Azure DevOps invalida.");
    return value;
  }
  private static string Ref(string branch) => branch.StartsWith("refs/heads/", StringComparison.Ordinal) ? branch : "refs/heads/" + branch;
  private static JsonObject Select(JsonObject source, params string[] fields)
  {
    var result = new JsonObject();
    foreach (var field in fields) if (source[field] is not null) result[field] = source[field]!.DeepClone();
    if (result.Count == 0) throw new DomainException("Informe os campos da operacao.");
    return result;
  }
  private static JsonArray FieldPatch(JsonObject a, bool testCase)
  {
    var fields = Copy(a, "fields")?.AsObject() ?? [];
    if (a["title"] is not null) fields["System.Title"] = Copy(a, "title");
    if (a["description"] is not null) fields["System.Description"] = Copy(a, "description");
    if (testCase && a["steps"] is not null) fields["Microsoft.VSTS.TCM.Steps"] = Copy(a, "steps");
    if (fields.Count == 0) throw new DomainException("Informe fields ou patch com os campos do work item.");
    return new JsonArray(fields.Select(p => (JsonNode?)new JsonObject { ["op"] = "add", ["path"] = "/fields/" + p.Key, ["value"] = p.Value?.DeepClone() }).ToArray());
  }
}
