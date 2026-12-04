using PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Composition;
using PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Execution;
using PeopleBudget.Orchestrator.TestCommon.Golden;
using PeopleBudget.Orchestrator.TestCommon.Prompts;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Providers.Cli;

/// <summary>
/// Caracterizacao (RIC-61): congela o texto final que a rota unificada MAF-CLI entrega ao
/// ICliSessionManager (preamble do ChatClientRouter + render do CliPromptRenderer sobre o
/// contexto composto do cenario golden). Desde o I7 o backend recebe as mensagens compostas —
/// o renderer junta secoes de user da mesma rodada e o texto final permanece identico ao golden
/// pre-switch.
///
/// <para>O repositorio do cenario e um diretorio TEMPORARIO de verdade, e nao o literal
/// <c>C:/repo</c>: o resolvedor de diretorio de trabalho so aceita caminho existente e, quando
/// nao acha, cai no repositorio do orquestrador (RIC-227, Frente 7). Com um caminho inexistente
/// o golden passava a caracterizar o FALLBACK — foi o que aconteceu, e o teste ficou vermelho
/// em toda maquina onde <c>C:/repo</c> nao existe. O caminho real e normalizado de volta para o
/// literal antes da comparacao, para o golden seguir estavel entre maquinas.</para>
/// </summary>
public class CliRenderedPromptGoldenTests
{
  private const string GoldenRepositoryPath = "C:/repo";

  [Fact]
  public async Task Execute_GoldenScenario_MafCliPromptMatchesApproved()
  {
    var scenario = new PromptGoldenScenario();
    var composed = await MafAgentComposerGoldenTests.ComposeAsync(scenario);
    var repository = Directory.CreateTempSubdirectory("pb-golden-repo");

    try
    {
      var request = CliPromptCapture.CreateRequest(scenario, composed) with
      {
        Workspace = scenario.Workspace with { RepositoryPath = repository.FullName }
      };

      var prompt = await CliPromptCapture.RunThroughMafBackendAsync(request);

      GoldenAssert.Matches(
        prompt.Replace(repository.FullName, GoldenRepositoryPath), "cli-prompt.maf-route");
    }
    finally
    {
      try { repository.Delete(recursive: true); }
      catch (IOException) { }
    }
  }
}
