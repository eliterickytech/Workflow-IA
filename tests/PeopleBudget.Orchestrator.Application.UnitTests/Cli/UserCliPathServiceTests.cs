using NSubstitute;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AiProviderAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider.AiProvider;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Cli;

/// <summary>
/// Roteamento por residencia + validacao do binario. Este servico e o unico ponto de escrita
/// de caminho de ferramenta: e aqui que "CLI de LLM vai para llmProviders[].resolvedPath" e
/// "so o binario oficial e aceito" deixam de ser convencao e viram codigo.
/// </summary>
public class UserCliPathServiceTests
{
  [Fact]
  public async Task GetAsync_ReadsUserFromRepositoryOnEveryCall()
  {
    var sut = Sut();
    var userId = Guid.NewGuid();
    await sut.SaveAsync(userId, new Dictionary<string, string?> { ["copilot"] = @"C:\first\copilot.cmd" });
    var first = await sut.GetAsync(userId);
    await sut.SaveAsync(userId, new Dictionary<string, string?> { ["copilot"] = @"C:\second\copilot.cmd" });
    var second = await sut.GetAsync(userId);
    Assert.Equal(@"C:\first\copilot.cmd", first.Single(p => p.Tool == "copilot").Path);
    Assert.Equal(@"C:\second\copilot.cmd", second.Single(p => p.Tool == "copilot").Path);
    await _users.Received(4).GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>());
  }

  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly IAiProviderRepository _providers = Substitute.For<IAiProviderRepository>();

  private readonly AiProviderAggregate _copilot = AiProviderAggregate.Create("github", null, false);
  private readonly AiProviderAggregate _claude = AiProviderAggregate.Create("anthropic", null, false);

  private readonly UserAggregate _user = UserAggregate.CreateWithMembership(
    UserProjectMembership.Create(ProjectId.CreateNew(), "u@x.com", "hash", null, "User"));

  /// <summary>Cenario padrao: as duas LLMs LIBERADAS ao usuario. Informar caminho pressupoe
  /// concessao — o servico grava no vinculo existente, nunca cria um.</summary>
  private UserCliPathService Sut(params AiProviderAggregate[] granted)
  {
    var grants = granted.Length == 0 ? new[] { _copilot, _claude } : granted;
    _user.Projects.First().SetLlmProviders(
      grants.Select(provider => UserLlmProviderRef.Create(provider.Id)).ToList());

    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(_user);
    _providers.ListActiveAsync(Arg.Any<CancellationToken>())
      .Returns(new List<AiProviderAggregate> { _copilot, _claude });
    return new UserCliPathService(_users, _providers);
  }

  private string? PathOf(AiProviderAggregate provider)
    => _user.Projects.First().LlmProviders
      .FirstOrDefault(reference => reference.LlmProviderId == provider.Id)?.ResolvedPath;

  [Fact]
  public async Task SaveAsync_CliDeLlm_ShouldGravarEmLlmProvidersENaoEmResolvedToolPaths()
  {
    var userId = Guid.NewGuid();

    await Sut().SaveAsync(userId, new Dictionary<string, string?>
    {
      ["copilot"] = @"C:\nvm4w\nodejs\copilot.cmd",
      ["node"] = @"C:\nvm4w\nodejs\node.exe",
    });

    Assert.Equal(@"C:\nvm4w\nodejs\copilot.cmd", PathOf(_copilot));
    Assert.False(_user.ResolvedToolPaths.ContainsKey("copilot"));
    Assert.Equal(@"C:\nvm4w\nodejs\node.exe", _user.ResolvedToolPaths["node"]);
    await _users.Received(1).UpdateAsync(_user, Arg.Any<CancellationToken>());
  }

  /// <summary>Ambos os tipos de caminho sao persistidos no usuario.</summary>
  [Fact]
  public async Task SaveAsync_ShouldPersistirAsDuasResidenciasNaBase()
  {
    var userId = Guid.NewGuid();

    await Sut().SaveAsync(userId, new Dictionary<string, string?>
    {
      ["copilot"] = @"C:\npm\copilot.cmd",
      ["git"] = @"C:\Git\git.exe",
    });

    await _users.Received(1).UpdateAsync(_user, Arg.Any<CancellationToken>());
  }

  [Theory]
  [InlineData("copilot", @"C:\Users\x\AppData\Roaming\Code\User\globalStorage\github.copilot-chat\copilotCli\copilot.bat")]
  [InlineData("copilot", @"C:\tools\copilot.exe")]
  [InlineData("claude", @"C:\tools\claude.cmd")]
  public async Task SaveAsync_BinarioForaDaListaAceita_ShouldLancar(string tool, string path)
  {
    var ex = await Assert.ThrowsAsync<DomainException>(() => Sut().SaveAsync(
      Guid.NewGuid(), new Dictionary<string, string?> { [tool] = path }));

    Assert.Contains(tool, ex.Message);
    await _users.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task SaveAsync_ValorVazio_ShouldLimparOCadastro()
  {
    var sut = Sut();
    await sut.SaveAsync(Guid.NewGuid(), new Dictionary<string, string?>
    {
      ["copilot"] = @"C:\npm\copilot.cmd",
      ["node"] = @"C:\node.exe",
    });

    await sut.SaveAsync(Guid.NewGuid(), new Dictionary<string, string?>
    {
      ["copilot"] = null,
      ["node"] = "   ",
    });

    Assert.Null(PathOf(_copilot));
    Assert.False(_user.ResolvedToolPaths.ContainsKey("node"));
  }

  /// <summary>
  /// Informar caminho para uma CLI NAO liberada e recusado — nao pode conceder a LLM por
  /// efeito colateral. <c>llmProviders[]</c> e a lista de permissao (RIC-149) e so o admin
  /// (ou o proprio usuario, explicitamente) concede.
  /// </summary>
  [Fact]
  public async Task SaveAsync_CliNaoLiberada_ShouldRecusarSemCriarVinculo()
  {
    var sut = Sut(_copilot);

    var ex = await Assert.ThrowsAsync<DomainException>(() => sut.SaveAsync(
      Guid.NewGuid(), new Dictionary<string, string?> { ["claude"] = @"C:\tools\claude.exe" }));

    Assert.Contains("nao esta liberada", ex.Message);
    Assert.DoesNotContain(
      _user.Projects.First().LlmProviders,
      reference => reference.LlmProviderId == _claude.Id);
  }

  /// <summary>Limpar o caminho de uma CLI nao liberada e no-op, nao erro: nao ha nada a
  /// remover e recusar so atrapalharia o save da tela inteira.</summary>
  [Fact]
  public async Task SaveAsync_LimpandoCliNaoLiberada_ShouldSerNoOp()
  {
    var sut = Sut(_copilot);

    await sut.SaveAsync(Guid.NewGuid(), new Dictionary<string, string?> { ["claude"] = null });

    Assert.DoesNotContain(
      _user.Projects.First().LlmProviders,
      reference => reference.LlmProviderId == _claude.Id);
  }

  [Fact]
  public async Task SaveAsync_SemProviderNoCatalogoParaACli_ShouldLancar()
  {
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(_user);
    _providers.ListActiveAsync(Arg.Any<CancellationToken>())
      .Returns(new List<AiProviderAggregate> { _claude });

    var sut = new UserCliPathService(_users, _providers);

    await Assert.ThrowsAsync<DomainException>(() => sut.SaveAsync(
      Guid.NewGuid(), new Dictionary<string, string?> { ["copilot"] = @"C:\npm\copilot.cmd" }));
  }

  [Fact]
  public async Task GetAsync_ShouldUnificarAsDuasResidencias()
  {
    var sut = Sut();
    await sut.SaveAsync(Guid.NewGuid(), new Dictionary<string, string?>
    {
      ["copilot"] = @"C:\npm\copilot.cmd",
      ["dotnet"] = @"C:\dotnet\dotnet.exe",
    });

    var items = await sut.GetAsync(Guid.NewGuid());

    Assert.Equal(2, items.Count);
    Assert.Equal(@"C:\npm\copilot.cmd", items.Single(item => item.Tool == "copilot").Path);
    Assert.Equal(@"C:\dotnet\dotnet.exe", items.Single(item => item.Tool == "dotnet").Path);
  }

  /// <summary>Chave ausente na requisicao preserva o valor anterior — a tela pode salvar so o
  /// que mudou sem apagar o resto.</summary>
  [Fact]
  public async Task SaveAsync_ChaveAusente_ShouldPreservarOValorAnterior()
  {
    var sut = Sut();
    await sut.SaveAsync(Guid.NewGuid(), new Dictionary<string, string?> { ["git"] = @"C:\Git\git.exe" });
    await sut.SaveAsync(Guid.NewGuid(), new Dictionary<string, string?> { ["node"] = @"C:\node.exe" });

    Assert.Equal(@"C:\Git\git.exe", _user.ResolvedToolPaths["git"]);
    Assert.Equal(@"C:\node.exe", _user.ResolvedToolPaths["node"]);
  }
}
