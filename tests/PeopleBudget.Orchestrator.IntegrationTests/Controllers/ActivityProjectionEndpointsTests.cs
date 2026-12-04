using System.Net;
using System.Net.Http.Json;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

/// <summary>
/// Endpoints de projecao de atividade — o que a CLI expunha como <c>ma sync</c>, <c>ma clean</c>,
/// <c>ma gate</c> e <c>ma status</c>.
///
/// <para>A capacidade so existia na CLI porque e casca fina sobre a Application via MediatR, e o
/// <c>ma-hooks</c> e Native AOT e fala por HTTP. Mover para la exigia estes endpoints de
/// qualquer forma — entao o endpoint E o destino.</para>
/// </summary>
[Collection("Integration")]
public class ActivityProjectionEndpointsTests
{
  private const string Base = "/api/catalog-sync/activities";
  private static readonly Guid QualquerSubProjeto = Guid.NewGuid();

  private readonly HttpClient _client;

  public ActivityProjectionEndpointsTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  /// <summary>
  /// Gate invalido responde 400 LISTANDO os aceitos. Sem a lista, quem digita o nome a mao fica
  /// sem saber o que tentar — e o nome do gate e digitado a mao por quem automatiza.
  /// </summary>
  [Fact]
  public async Task Gate_NomeInvalido_Responde400ComOsAceitos()
  {
    var response = await _client.PostAsync($"{Base}/RIC-999/gates/nao-existe", null);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

    var corpo = await response.Content.ReadAsStringAsync();
    Assert.Contains("CodeInPr", corpo);
    Assert.Contains("ArtifactsSynced", corpo);
    Assert.Contains("RagIndexed", corpo);
  }

  /// <summary>
  /// A forma com hifen que a CLI usava (<c>code-in-pr</c>) continua valendo. Recusa-la
  /// transformaria a migracao de comando para endpoint em quebra para quem ja automatizou — o
  /// 400 aqui significaria "gate desconhecido", e nao e isso.
  /// </summary>
  [Theory]
  [InlineData("code-in-pr")]
  [InlineData("artifacts-synced")]
  [InlineData("rag-indexed")]
  [InlineData("CodeInPr")]
  public async Task Gate_FormaAntigaComHifen_EReconhecida(string gate)
  {
    var response = await _client.PostAsync($"{Base}/RIC-999/gates/{gate}", null);

    Assert.NotEqual(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.NotEqual(HttpStatusCode.NotFound, response.StatusCode);
  }

  /// <summary>Projetar sem destino e erro de quem chama, nao falha de servidor: o caminho e o
  /// unico dado que o handler nao consegue inferir.</summary>
  [Fact]
  public async Task Sync_SemCaminhoDeDestino_Responde400()
  {
    var response = await _client.PostAsJsonAsync($"{Base}/RIC-999/projection", new
    {
      projectId = Guid.NewGuid(),
      subProjectId = QualquerSubProjeto,
      subProjectRootPath = ""
    });

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  /// <summary>Consultar projecao que nao existe devolve 404, nao lista vazia: a ausencia de
  /// projecao e informacao, e a tela precisa distinguir "nunca projetou" de "projetou vazio".</summary>
  [Fact]
  public async Task Status_SemProjecao_Responde404()
  {
    var response = await _client.GetAsync($"{Base}/RIC-999/projection/{QualquerSubProjeto}");

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  /// <summary>Os quatro verbos existem. Um 405 aqui significaria rota registrada com metodo
  /// errado — falha silenciosa para quem chama.</summary>
  [Fact]
  public async Task Clean_UsaDelete_NaoPost()
  {
    var response = await _client.DeleteAsync($"{Base}/RIC-999/projection/{QualquerSubProjeto}");

    Assert.NotEqual(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    Assert.NotEqual(HttpStatusCode.NotFound, response.StatusCode);
  }

  /// <summary>ISSUE em branco e recusada antes de chegar ao handler.</summary>
  [Fact]
  public async Task Sync_IssueEmBranco_NaoChegaAoHandler()
  {
    var response = await _client.PostAsJsonAsync($"{Base}/%20/projection", new
    {
      projectId = Guid.NewGuid(),
      subProjectId = QualquerSubProjeto,
      subProjectRootPath = "C:/tmp/x"
    });

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }
}
