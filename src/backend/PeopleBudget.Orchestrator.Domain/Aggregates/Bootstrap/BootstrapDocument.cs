using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Bootstrap;

/// <summary>
/// Arquivo de bootstrap dos agentes versionado no banco e POR PROJETO (RIC-280). Persistido na
/// colecao <c>bootstrap_documents</c>.
///
/// <para>Sao dois arquivos. O <c>AGENTS.md</c> da raiz e GENERICO: so fala do harness e da
/// execucao pelo Portal, igual para todo projeto, porque o hub atende muitos projetos e a raiz e
/// uma so. O que e do projeto (subprojetos, workflows, agentes, servidores MCP) fica em
/// <c>.ai/&lt;slug&gt;/PROJECT.md</c>, dentro da area do proprio projeto.</para>
///
/// <para>Existem dois tipos de documento. O <b>modelo compartilhado</b> (<see cref="ProjectId"/>
/// nulo) guarda o texto com os marcadores, um por arquivo, com o nome do modelo em
/// <see cref="FileName"/>. O <b>documento do projeto</b> guarda a ultima renderizacao
/// (<see cref="RenderedContent"/>), o hash dela e o numero de versao, com o caminho do arquivo em
/// <see cref="FileName"/>; o texto-base e o do modelo compartilhado, a menos que o projeto tenha
/// uma sobrescrita propria em <see cref="Template"/>.</para>
///
/// <para>A RIC-264 tirou o AGENTS.md do banco porque a versao guardada era UNICA para todos os
/// projetos e sobrescrevia o git com texto velho. O que muda aqui e a unidade: um documento
/// por projeto, renderizado a partir do catalogo daquele projeto, e materializado em disco
/// apenas por acao explicita (Sincronizacao do Ambiente). O arquivo em disco e copia
/// descartavel — regra DbToFile — e nunca volta para o banco.</para>
/// </summary>
public class BootstrapDocument : AggregateRoot<BootstrapDocumentId>, IProjectScoped
{
  /// <summary>Nome do arquivo de bootstrap canonico lido por todas as LLMs. E tambem o nome do
  /// modelo e o caminho do arquivo, na raiz.</summary>
  public const string AgentsFileName = "AGENTS.md";

  /// <summary>Nome do modelo do arquivo do projeto. O documento de cada projeto fica em
  /// <see cref="PathFor"/>: <c>.ai/&lt;slug&gt;/PROJECT.md</c>.</summary>
  public const string ProjectFileName = "PROJECT.md";

  /// <summary>Modelos de bootstrap que todo projeto recebe, na ordem de leitura.</summary>
  public static readonly IReadOnlyList<string> TemplateNames = [AgentsFileName, ProjectFileName];

  /// <summary>Caminho, relativo a raiz do repositorio, do arquivo que o modelo produz no projeto.</summary>
  /// <param name="templateName">Nome do modelo (<see cref="AgentsFileName"/> ou <see cref="ProjectFileName"/>).</param>
  /// <param name="projectSlug">Slug do projeto.</param>
  public static string PathFor(string templateName, string projectSlug)
    => string.Equals(templateName, ProjectFileName, StringComparison.Ordinal)
      ? $".ai/{projectSlug}/{ProjectFileName}"
      : templateName;

  /// <summary>Projeto dono do documento. Nulo = modelo compartilhado, que nunca e materializado.</summary>
  public Guid? ProjectId { get; private set; }

  /// <summary>Caminho relativo a raiz do repositorio (ex.: <c>AGENTS.md</c>).</summary>
  public string FileName { get; private set; } = default!;

  /// <summary>Texto com os marcadores. Obrigatorio no modelo compartilhado; no documento de
  /// projeto e a SOBRESCRITA opcional — nulo significa "segue o modelo compartilhado", que e o
  /// caso normal: corrigir o modelo uma vez corrige todos os projetos.</summary>
  public string? Template { get; private set; }

  /// <summary>Ultima renderizacao do projeto (marcadores resolvidos). Vazio no modelo compartilhado
  /// e no documento de projeto que ainda nao foi renderizado.</summary>
  public string RenderedContent { get; private set; } = string.Empty;

  /// <summary>Hash canonico de <see cref="RenderedContent"/>. Nulo enquanto nao houve renderizacao.
  /// E o que o disco e o hook comparam para dizer se o arquivo local esta em dia.</summary>
  public string? ContentHash { get; private set; }

  /// <summary>Hash canonico do NUCLEO da renderizacao: o texto com o catalogo resolvido e os
  /// marcadores volateis (versao, data, autor) ainda no lugar. E o que decide se ha versao nova:
  /// comparar o texto final consigo mesmo faria a data da versao anterior parecer mudanca.</summary>
  public string? CoreHash { get; private set; }

  /// <summary>Versao da renderizacao. Incrementa apenas quando o conteudo renderizado muda —
  /// editar o template sem efeito no texto final nao gera versao nova.</summary>
  public SemanticVersion Version { get; private set; } = default!;

  public bool IsActive { get; private set; }

  public DateTime CreatedAt { get; private set; }
  public DateTime UpdatedAt { get; private set; }
  public Guid CreatedBy { get; private set; }
  public Guid? UpdatedBy { get; private set; }

  /// <summary>True para o modelo compartilhado, que serve de base aos documentos de projeto.</summary>
  public bool IsSharedTemplate => ProjectId is null;

  private BootstrapDocument() { }

  /// <summary>Cria o modelo compartilhado de um arquivo de bootstrap.</summary>
  public static BootstrapDocument CreateSharedTemplate(string fileName, string template, Guid createdBy)
  {
    if (string.IsNullOrWhiteSpace(template))
      throw new DomainException($"Modelo compartilhado '{fileName}' exige o texto com os marcadores.");

    var document = Create(null, fileName, createdBy);
    document.Template = template;
    return document;
  }

  /// <summary>Cria o documento de UM projeto, ainda sem renderizacao e seguindo o modelo compartilhado.</summary>
  public static BootstrapDocument CreateForProject(Guid projectId, string fileName, Guid createdBy)
  {
    if (projectId == Guid.Empty)
      throw new DomainException("Documento de bootstrap de projeto exige o projeto.");

    return Create(projectId, fileName, createdBy);
  }

  private static BootstrapDocument Create(Guid? projectId, string fileName, Guid createdBy)
  {
    if (string.IsNullOrWhiteSpace(fileName))
      throw new DomainException("Documento de bootstrap exige o nome do arquivo.");

    var now = DateTime.UtcNow;
    return new BootstrapDocument
    {
      Id = BootstrapDocumentId.CreateNew(),
      ProjectId = projectId,
      FileName = fileName.Trim().Replace('\\', '/'),
      Template = null,
      RenderedContent = string.Empty,
      ContentHash = null,
      Version = SemanticVersion.Initial,
      IsActive = true,
      CreatedAt = now,
      UpdatedAt = now,
      CreatedBy = createdBy
    };
  }

  /// <summary>
  /// Substitui o texto do modelo. Retorna false quando nada muda. No modelo compartilhado o
  /// texto e obrigatorio; no documento de projeto, vazio ou nulo REMOVE a sobrescrita e o
  /// projeto volta a seguir o compartilhado. A versao NAO incrementa aqui: ela segue o
  /// conteudo renderizado, que so e recalculado em <see cref="ApplyRender"/>.
  /// </summary>
  public bool UpdateTemplate(string? template, Guid updatedBy)
  {
    var normalized = string.IsNullOrWhiteSpace(template) ? null : template;
    if (IsSharedTemplate && normalized is null)
      throw new DomainException($"Modelo compartilhado '{FileName}' exige o texto com os marcadores.");
    if (string.Equals(Template, normalized, StringComparison.Ordinal))
      return false;

    Template = normalized;
    Touch(updatedBy);
    return true;
  }

  /// <summary>
  /// Registra uma renderizacao. Retorna false quando o nucleo e o mesmo da renderizacao atual:
  /// o catalogo mudou em algo que nao aparece no arquivo, e nao ha versao nova a anunciar.
  /// </summary>
  /// <param name="rendered">Texto final, com todos os marcadores resolvidos.</param>
  /// <param name="contentHash">Hash canonico de <paramref name="rendered"/>.</param>
  /// <param name="coreHash">Hash canonico do nucleo (sem versao, data e autor).</param>
  /// <param name="version">Versao que o texto renderizado carrega. Quem renderiza decide se
  /// incrementa (conteudo mudou) ou mantem (primeira renderizacao), porque o numero entra no
  /// proprio texto e precisa ser conhecido antes do hash.</param>
  public bool ApplyRender(string rendered, string contentHash, string coreHash, SemanticVersion version, Guid updatedBy)
  {
    if (IsSharedTemplate)
      throw new DomainException("O modelo compartilhado nao e renderizado; renderize o documento do projeto.");
    if (string.IsNullOrWhiteSpace(contentHash) || string.IsNullOrWhiteSpace(coreHash))
      throw new DomainException("Renderizacao exige o hash do conteudo e o hash do nucleo.");
    if (string.Equals(CoreHash, coreHash, StringComparison.Ordinal))
      return false;

    RenderedContent = rendered ?? string.Empty;
    ContentHash = contentHash;
    CoreHash = coreHash;
    Version = version;
    Touch(updatedBy);
    return true;
  }

  public void Deactivate(Guid updatedBy)
  {
    if (!IsActive) return;
    IsActive = false;
    Touch(updatedBy);
  }

  private void Touch(Guid updatedBy)
  {
    UpdatedAt = DateTime.UtcNow;
    if (updatedBy != default)
      UpdatedBy = updatedBy;
  }
}
