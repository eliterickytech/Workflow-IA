namespace PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

/// <summary>Catalogo de processos da Sincronizacao do Ambiente (RIC-197, secao 7 da
/// spec do modulo): keys estaveis + textos exibidos na tela. A ordem AQUI e a ordem
/// de execucao e de exibicao.
///
/// <para><b>O AGENTS.md entra aqui POR PROJETO (RIC-280).</b> A RIC-264 o tinha tirado porque o
/// banco guardava uma versao unica para todos os projetos e a subida da API a reescrevia por
/// cima do git. Agora o documento e do projeto ativo, renderizado do catalogo dele, versionado,
/// e so chega ao disco por este processo — nunca no boot, nunca no login, nunca ao lancar
/// atividade. Os arquivos nativos dos harnesses sao instalados no perfil do usuario
/// a partir do catalogo.</para></summary>
public static class EnvironmentSyncCatalog
{
  public const string ReadInputs = "read-inputs";
  public const string SkillsCatalog = "skills-catalog";
  public const string LessonsLearned = "lessons-learned";
  public const string McpConfig = "mcp-config";
  public const string SubProjectInstructions = "subproject-instructions";
  public const string SubProjectDiagrams = "subproject-diagrams";
  public const string Templates = "templates";
  public const string CatalogFiles = "catalog-files";
  public const string HarnessCredential = "harness-credential";
  public const string Bootstrap = "bootstrap";
  public const string Record = "record";

  public sealed record ProcessDefinition(string Key, string DisplayName, string Description, string ToolTip);

  public static readonly IReadOnlyList<ProcessDefinition> Definitions = new List<ProcessDefinition>
  {
    new(ReadInputs, "Lendo providers liberados e permissoes",
      "Resolve os provedores de IA liberados ao usuario e as permissoes do projeto ativo antes de qualquer escrita.",
      "Le os provedores de IA liberados para voce e as permissoes do projeto ativo. Nada e gravado nesta etapa."),
    new(SkillsCatalog, "Materializando skills do projeto",
      "Projeta em .ai/<slug>/skills/ as skills que o projeto ativo enxerga (proprias e compartilhadas cujo requires o projeto satisfaz), com os anexos, e remove a pasta antiga .ai/_shared/skills.",
      "Grava em .ai/<slug>/skills/ so as skills que valem para este projeto (ex.: Jira ou Linear, nunca os dois)."),
    new(LessonsLearned, "Sincronizando licoes aprendidas",
      "Envia e recebe as licoes aprendidas do projeto ativo.",
      "Sincroniza as licoes aprendidas entre o repositorio e o banco. Conflitos preservam as duas versoes."),
    new(SubProjectInstructions, "Instrucoes de subprojeto",
      "Atualiza as instrucoes de cada subprojeto do projeto ativo nas pastas de stack, comparando por hash.",
      "Atualiza as instrucoes de cada subprojeto nas pastas, comparando por hash."),
    new(SubProjectDiagrams, "Diagramas de subprojeto",
      "Projeta os diagramas de cada subprojeto do projeto ativo para as pastas de stack.",
      "Escreve os diagramas de cada subprojeto nas pastas de stack."),
    new(Templates, "Materializando templates",
      "Projeta os templates do catalogo (PR, agentes, memoria) para .ai/, comparando por hash.",
      "Copia os templates do catalogo para as pastas .ai/ do projeto e as compartilhadas."),
    new(HarnessCredential, "Sincronizando a credencial do harness",
      "Grava a credencial do projeto ativo no perfil local do usuario.",
      "Disponibiliza a credencial para a CLI e o MCP locais."),
    new(CatalogFiles, "Materializando arquivos de catalogo",
      "Projeta os arquivos de catalogo por projeto declarados no banco.",
      "Escreve os arquivos de catalogo por projeto declarados no banco."),
    new(Bootstrap, "Materializando o AGENTS.md do projeto",
      "Renderiza o AGENTS.md do projeto ativo a partir dos workflows, agentes e servidores MCP cadastrados, versiona no banco e grava na raiz do repositorio quando o arquivo local diverge.",
      "Grava na raiz o AGENTS.md do projeto ativo, na versao do banco. O arquivo local e sobrescrito."),
    new(McpConfig, "Instalando o Workflow AI no perfil do usuario",
      "Instala o runtime, hooks, MCP, instrucoes e habilidades no perfil do usuario.",
      "Instala os arquivos do catalogo e prepara o workspace do Kiro IDE no perfil do usuario."),
    new(Record, "Registrando materializacao",
      "Persiste o resultado da sincronizacao (aggregate user_sync_control) com os hashes por processo.",
      "Registra o resultado da sincronizacao (aggregate) e os hashes."),
  };
}
