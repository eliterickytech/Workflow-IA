using System.Text.Json;
using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Queries.DevOps;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

/// <summary>
/// Contexto de Pull Request do Azure DevOps como tool do gateway. A skill <c>git-pr-open</c>
/// chamava <c>GET /api/devops/pr-context/{repo}</c> com o token lido de
/// <c>~/.peoplebudget/sessions</c> e a URL de <c>PEOPLEBUDGET_BASE_URL</c>; pela tool, a chamada ja
/// chega autenticada pelo gateway e nada vem do ambiente.
/// </summary>
public sealed class DevOpsMcpToolSet : INativeMcpToolSet
{
  internal const string PrContext = "devops_pr_context";

  /// <summary>So serve a projeto cujo repositorio e o Azure DevOps.</summary>
  private static readonly IReadOnlyList<string> AzureDevOpsOnly = ["repository:azuredevops"];

  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private static readonly IReadOnlyList<NativeMcpTool> Catalog =
  [
    new NativeMcpTool(
      PrContext,
      "Contexto para abrir Pull Request de um repositorio do projeto, lido do cadastro. Retorna JSON com { repoName, targetBranch, azureOrganization, azureProject, prTemplateName }.",
      """
      {"type":"object","properties":{"repoKey":{"type":"string","description":"Nome do repositorio no Azure DevOps (ex.: hr-peoplebudget-management)"}},"required":["repoKey"]}
      """,
      AzureDevOpsOnly),
  ];

  private readonly IMediator _mediator;

  public DevOpsMcpToolSet(IMediator mediator) => _mediator = mediator;

  public IReadOnlyList<NativeMcpTool> Tools => Catalog;

  public bool Handles(string toolName)
    => Catalog.Any(tool => string.Equals(tool.Name, toolName, StringComparison.OrdinalIgnoreCase));

  public async Task<string> InvokeAsync(
    string toolName,
    IReadOnlyDictionary<string, object> arguments,
    CancellationToken ct = default)
  {
    if (!string.Equals(toolName, PrContext, StringComparison.OrdinalIgnoreCase))
      throw new ArgumentException($"Tool '{toolName}' nao pertence ao conjunto de DevOps.");

    var repoKey = NativeMcpArguments.Required(arguments, "repoKey");
    var context = await _mediator.Send(new GetPrContextByRepoQuery(repoKey), ct)
      ?? throw new DomainException(
        $"Sem contexto de PR no banco para o repositorio '{repoKey}'. Cadastre o subprojeto e o DevOps do projeto no Portal.");

    return JsonSerializer.Serialize(context, JsonOptions);
  }
}
