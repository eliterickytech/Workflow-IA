using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Shared.Integrations;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

/// <summary>Testa a conexao com tracker/repositorio (nao persiste nada).</summary>
public record TestConnectionCommand(
  string UserId,
  TestConnectionRequest Request,
  string? ProjectId = null) : IRequest<TestConnectionResult>;

/// <summary>
/// Testa a conexao com o valor digitado na tela; PAT em branco significa "use o que ja esta
/// cadastrado", e nesse caso a credencial vem do resolvedor unico — este handler nao le o banco
/// nem decifra segredo por conta propria (era mais uma copia da mesma busca).
/// </summary>
public class TestConnectionCommandHandler : IRequestHandler<TestConnectionCommand, TestConnectionResult>
{
  private readonly IIntegrationCredentialProvider _credentials;
  private readonly IConnectionTester _tester;

  public TestConnectionCommandHandler(
    IIntegrationCredentialProvider credentials, IConnectionTester tester)
  {
    _credentials = credentials;
    _tester = tester;
  }

  /// <summary>Chave canonica da integracao a partir do provider que a tela informou.</summary>
  private static string? KindOf(string? provider) => (provider ?? string.Empty).Trim().ToLowerInvariant() switch
  {
    "jira" => IntegrationEnvironment.Jira,
    "linear" => IntegrationEnvironment.Linear,
    "azuredevops" or "azure-devops" => IntegrationEnvironment.AzureDevOps,
    "github" => IntegrationEnvironment.GitHub,
    "bitbucket" => IntegrationEnvironment.Bitbucket,
    "gitlab" => IntegrationEnvironment.GitLab,
    _ => null
  };

  public async Task<TestConnectionResult> Handle(TestConnectionCommand command, CancellationToken ct)
  {
    var req = command.Request;
    var pat = req.Pat?.Trim();
    var isRepository = string.Equals(req.Kind, "repository", StringComparison.OrdinalIgnoreCase);

    if (string.IsNullOrEmpty(pat))
    {
      if (!Guid.TryParse(command.UserId, out var owner))
        throw new UserNotFoundException(command.UserId);

      var kind = KindOf(req.Provider);
      if (kind is null)
        return new TestConnectionResult(false, $"Provider desconhecido: '{req.Provider}'.");

      Guid? projectId = Guid.TryParse(command.ProjectId, out var project) ? project : null;
      var role = isRepository ? IntegrationRoles.Repository : IntegrationRoles.Tracker;

      var credential = await _credentials.GetAsync(kind, owner, projectId, role, ct);
      if (credential is null)
        return new TestConnectionResult(false, "Nenhum PAT configurado; informe o token para testar.");

      pat = credential.Secret;
    }

    var input = new ConnectionTestInput(
      req.Kind ?? string.Empty,
      req.Provider ?? string.Empty,
      req.User ?? string.Empty,
      req.Host, req.Organization, req.Project, pat!);

    return await _tester.TestAsync(input, ct);
  }
}
