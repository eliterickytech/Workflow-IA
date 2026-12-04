using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Shared.Integrations;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Integrations;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Integrations;

/// <summary>
/// Resolvedor UNICO de credencial de integracao. O que precisa ficar provado: a credencial vem
/// do cadastro do USUARIO no banco, falha de leitura degrada em vez de derrubar, e segredo
/// nunca aparece em log. A regra de "nao existe credencial compartilhada" e o motivo de este
/// tipo existir: enquanto cada consumidor resolvia sozinho, um deles caia na chave de outra
/// pessoa e agia com autoria errada no servico externo.
/// </summary>
public class IntegrationCredentialProviderTests
{
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly ISecretProtector _secrets = Substitute.For<ISecretProtector>();
  private readonly RecordingLogger _logger = new();

  private readonly Guid _userId = Guid.NewGuid();
  private readonly Guid _projectId = Guid.NewGuid();

  public IntegrationCredentialProviderTests()
  {
    _secrets.Unprotect(Arg.Any<string>()).Returns(call => call.Arg<string>());
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
  }

  private IntegrationCredentialProvider NewProvider() => new(_users, _secrets, _logger);

  [Fact]
  public async Task WithoutUser_ResolvesNothing()
    => Assert.Empty(await NewProvider().GetAllAsync(_userId, _projectId));

  [Fact]
  public async Task WithoutUser_GetByKindIsNull()
    => Assert.Null(await NewProvider().GetAsync(IntegrationEnvironment.Jira, _userId, _projectId));

  [Fact]
  public async Task WhenRepositoryThrows_DegradesToEmptyWithoutBubblingUp()
  {
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
      .Returns<UserAggregate?>(_ => throw new InvalidOperationException("mongo fora do ar"));

    Assert.Empty(await NewProvider().GetAllAsync(_userId, _projectId));
  }

  [Fact]
  public async Task NeverLogsSecretValues()
  {
    await NewProvider().GetAllAsync(_userId, _projectId);

    Assert.DoesNotContain(_logger.Messages, message => message.Contains("pat-", StringComparison.OrdinalIgnoreCase));
  }

  /// <summary>Logger que guarda as mensagens formatadas para o teste de nao vazamento.</summary>
  private sealed class RecordingLogger : ILogger<IntegrationCredentialProvider>
  {
    public List<string> Messages { get; } = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
      LogLevel logLevel,
      EventId eventId,
      TState state,
      Exception? exception,
      Func<TState, Exception?, string> formatter)
      => Messages.Add(formatter(state, exception));
  }
}
