using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;
using PeopleBudget.Orchestrator.RAG.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

/// <summary>
/// De ONDE a chave OpenAI e lida, e o que o log diz quando nao ha (RIC-234).
///
/// <para>Levantado em 10/08/2026: o log afirmava "no usable OpenAI API key was found in
/// <b>llm_providers</b> or user tokens", mas o codigo consulta UMA fonte so — os tokens
/// cifrados do usuario. Pior: havia uma chave real de 164 caracteres em TEXTO PURO em
/// `llm_providers`, sobrevivente da M093, que ninguem lia. A mensagem mandava procurar
/// exatamente onde o codigo nao olha, e onde a credencial nao devia estar.</para>
///
/// <para>A M230 removeu a chave orfa. Estes testes travam o outro lado: a mensagem tem de
/// nomear a fonte REAL, e nao pode voltar a citar `llm_providers` como se fosse lida.</para>
/// </summary>
public class OpenAIKeySourceTests
{
  private sealed class CapturingLogger : ILogger<OpenAIConnectionResolver>
  {
    public List<string> Warnings { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
      LogLevel logLevel, EventId eventId, TState state, Exception? exception,
      Func<TState, Exception?, string> formatter)
    {
      if (logLevel == LogLevel.Warning)
        Warnings.Add(formatter(state, exception));
    }
  }

  private static (OpenAIConnectionResolver Sut, CapturingLogger Log) Arrange()
  {
    var logger = new CapturingLogger();

    var users = Substitute.For<IUserRepository>();
    users.GetByIdAsync(Arg.Any<Domain.ValueObjects.UserId>(), Arg.Any<CancellationToken>())
      .Returns((Domain.Aggregates.User.User?)null);

    var sut = new OpenAIConnectionResolver(
      Options.Create(new AiSettings()),
      Substitute.For<IAiProviderRepository>(),
      users,
      Substitute.For<ISecretProtector>(),
      Substitute.For<IOpenAIConnectionContextAccessor>(),
      logger);

    return (sut, logger);
  }

  [Fact]
  public async Task SemToken_ShouldDevolverNuloEmVezDeLancar()
  {
    var (sut, _) = Arrange();

    Assert.Null(await sut.ResolveAsync());
  }

  /// <summary>
  /// A mensagem precisa apontar o caminho que o codigo REALMENTE le. A anterior mandava
  /// procurar em `llm_providers`, que nunca e consultado aqui — quem seguisse a instrucao
  /// cadastraria a chave no lugar errado e continuaria sem busca semantica.
  /// </summary>
  [Fact]
  public async Task SemToken_ShouldNomearAFonteRealNoAviso()
  {
    var (sut, log) = Arrange();

    await sut.ResolveAsync();

    var aviso = Assert.Single(log.Warnings.Where(w => w.Contains("OpenAI")));
    Assert.Contains("apiTokenEncrypted", aviso);
    Assert.Contains("Configuracao pessoal", aviso);
  }

  /// <summary>
  /// O aviso pode CITAR `llm_providers`, mas so para dizer que ela nao guarda chave. O que nao
  /// pode e apresenta-la como fonte consultada, que era o texto anterior.
  /// </summary>
  [Fact]
  public async Task SemToken_ShouldNaoApresentarLlmProvidersComoFonte()
  {
    var (sut, log) = Arrange();

    await sut.ResolveAsync();

    var aviso = Assert.Single(log.Warnings.Where(w => w.Contains("OpenAI")));
    Assert.DoesNotContain("found in llm_providers", aviso);
    Assert.Contains("NAO guarda chave", aviso);
  }

  /// <summary>Sem chave a busca continua, por indice lexico. O aviso precisa dizer isso: um
  /// alerta que nao explica a consequencia vira ruido que se aprende a ignorar.</summary>
  [Fact]
  public async Task SemToken_ShouldExplicarOEfeito()
  {
    var (sut, log) = Arrange();

    await sut.ResolveAsync();

    var aviso = Assert.Single(log.Warnings.Where(w => w.Contains("OpenAI")));
    Assert.Contains("lexic", aviso, StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>
  /// O resolver NAO pode ler `IAiProviderRepository` atras de chave: e a colecao
  /// `llm_providers`, que desde a M093 nao guarda credencial. Se alguem reintroduzir essa
  /// leitura, a chave em texto puro volta a ser fonte valida — e foi assim que uma sobreviveu
  /// ate 10/08/2026.
  /// </summary>
  [Fact]
  public async Task NuncaDeveBuscarChaveNaColecaoDeProviders()
  {
    var logger = new CapturingLogger();
    var providers = Substitute.For<IAiProviderRepository>();
    var users = Substitute.For<IUserRepository>();
    users.GetByIdAsync(Arg.Any<Domain.ValueObjects.UserId>(), Arg.Any<CancellationToken>())
      .Returns((Domain.Aggregates.User.User?)null);

    var sut = new OpenAIConnectionResolver(
      Options.Create(new AiSettings()), providers, users,
      Substitute.For<ISecretProtector>(),
      Substitute.For<IOpenAIConnectionContextAccessor>(), logger);

    await sut.ResolveAsync();

    await providers.DidNotReceive().ListActiveAsync(Arg.Any<CancellationToken>());
    await providers.DidNotReceive().GetDefaultAsync(Arg.Any<CancellationToken>());
  }
}
