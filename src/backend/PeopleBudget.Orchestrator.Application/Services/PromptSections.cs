using System.Globalization;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptForm;
using PeopleBudget.Orchestrator.Domain.Aggregates.SharedInstruction;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Formatacao canonica das secoes do prompt (RIC-61 I6): fonte UNICA do texto
/// consumido pelo MafAgentComposer (instructions + mensagens nativas M.E.AI).
/// O PromptBuilder foi removido; a rota MAF e a unica viva e os goldens
/// (`cli-prompt.maf-route.approved.txt`) protegem este texto — qualquer
/// mudanca aqui e deliberada.
/// </summary>
public static class PromptSections
{
  public const int MaxProjectContextChars = 16000;

  public const int KnowledgeTokenBudget = 128000;

  /// <summary>Prefixo da categoria dos blocos de formato de artefato. A
  /// categoria completa carrega o id do template
  /// (`output-format:product-owner.business-context`), preservando o conteudo
  /// byte-identico ao arquivo de origem para o sync/proveniencia. Esses blocos
  /// NAO entram em AGENT INSTRUCTIONS: sao renderizados na secao OUTPUT FORMAT,
  /// junto do TASK.</summary>
  public const string OutputFormatCategoryPrefix = "output-format";
  public const string OutputTemplateCategoryPrefix = "output-format-template:";

  private static bool IsOutputFormat(AgentInstruction instruction)
    => instruction.Category.StartsWith(OutputFormatCategoryPrefix, StringComparison.OrdinalIgnoreCase);

  /// <summary>
  /// Resolve os placeholders do texto autorado ({Activity}, {Project}, {tracker}).
  /// Ate aqui nada os substituia — so o OutputArtifactPath trocava {Activity} —
  /// entao o modelo lia "Voce e o Product Owner do projeto {Project}" ao pe da
  /// letra, 12 vezes por prompt. Os valores vem da execucao, entao a
  /// substitucao e por-tenant de graca.
  ///
  /// {tracker} vira a palavra generica: o provider concreto e binding dinamico
  /// (skill injetada) e nomea-lo no prompt contrariaria o guardrail global
  /// "usar so as skills injetadas; nao hardcodar por nome".
  /// </summary>
  public static string ResolvePlaceholders(
    string text, string activity, IReadOnlyCollection<string> projects)
  {
    if (string.IsNullOrEmpty(text))
      return text;

    var project = projects.Count > 0 ? string.Join(", ", projects) : "(nao informado)";

    return text
      .Replace("{Activity}", activity, StringComparison.OrdinalIgnoreCase)
      .Replace("{Project}", project, StringComparison.OrdinalIgnoreCase)
      .Replace("{tracker}", "tracker", StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>
  /// Resolve os placeholders de CAMINHO — <c>{slug}</c> e <c>{ISSUE}</c> — a partir da pasta
  /// de entregas, que ja chega no formato <c>.../data/{slug}/out/{ISSUE}</c> (RIC-233).
  ///
  /// <para>Sem isso o agente le <c>data/{slug}/out/{ISSUE}/</c> ao pe da letra e sai
  /// procurando: na execucao de 09/08/2026 as QUATRO primeiras voltas do SystemsArchitect
  /// foram comandos <c>ls</c> atras dessas pastas, a 90 mil tokens cada.</para>
  ///
  /// <para><b>Nao aplicar no OUTPUT FORMAT.</b> La os placeholders sao o GABARITO do documento
  /// que o agente deve escrever (<c>#&#32;Refinamento Tecnico - {chave-da-issue}</c>,
  /// <c>| {chave} | {texto} |</c>) — resolve-los destruiria a instrucao. Nem na TASK, que
  /// carrega markup do proprio tracker. Este metodo e para texto que descreve ONDE procurar,
  /// nao para texto que ensina o que escrever.</para>
  /// </summary>
  public static string ResolvePathPlaceholders(string text, string? deliverablesPath)
  {
    if (string.IsNullOrEmpty(text) || string.IsNullOrWhiteSpace(deliverablesPath))
      return text;

    var (slug, issue) = SplitDeliverables(deliverablesPath);

    if (slug is not null)
      text = text.Replace("{slug}", slug, StringComparison.OrdinalIgnoreCase);

    if (issue is not null)
      text = text.Replace("{ISSUE}", issue, StringComparison.Ordinal);

    return text;
  }

  /// <summary>
  /// Extrai <c>slug</c> e <c>ISSUE</c> de <c>.../data/{slug}/out/{ISSUE}</c>.
  ///
  /// <para>Ancora no segmento <c>out</c> em vez de contar posicoes a partir do fim: o caminho
  /// absoluto varia por maquina, e contar de tras para frente quebraria no dia em que a
  /// convencao ganhar um nivel.</para>
  /// </summary>
  private static (string? Slug, string? Issue) SplitDeliverables(string deliverablesPath)
  {
    var parts = deliverablesPath
      .Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    var outIndex = Array.FindLastIndex(parts, part => part.Equals("out", StringComparison.OrdinalIgnoreCase));

    if (outIndex <= 0 || outIndex + 1 >= parts.Length)
      return (null, null);

    return (parts[outIndex - 1], parts[outIndex + 1]);
  }

  /// <summary>Normalizacao canonica da lista de projetos (trim + dedup
  /// case-insensitive), identica nos dois consumidores.</summary>
  public static List<string> NormalizeProjects(IEnumerable<string> projects)
    => projects
      .Where(project => !string.IsNullOrWhiteSpace(project))
      .Select(project => project.Trim())
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList();

  /// <summary>Estimativa de tokens por tamanho de string (mesma regra desde o
  /// legado; uso real de tokens e follow-up da RIC-61).</summary>
  public static int EstimateTokens(string systemPrompt, string userPrompt)
    => (systemPrompt.Length + userPrompt.Length) / 4;

  /// <param name="shortPath">
  /// No caminho curto a <c>Description</c> do agente NAO entra (RIC-233).
  ///
  /// <para>Ela descreve o papel COMPLETO — a do SystemsArchitect diz "transforma requisitos em
  /// refinamento tecnico executavel" — e nao e governada pela forma de prompt. Medido em
  /// 10/08/2026: mesmo com a forma curta ativa e o `OUTPUT FORMAT` suprimido, o agente
  /// continuou escrevendo o documento, porque o system prompt seguia mandando produzi-lo.
  /// Duas ordens contraditorias no mesmo prompt, e ele obedeceu a mais antiga.</para>
  /// </param>
  public static string BuildSystemSection(Agent agent, bool shortPath = false)
  {
    var description = shortPath
      ? "Neste passo voce NAO produz o refinamento: ele ja existe. Voce o valida, declara o "
        + "impacto e prepara as branches. As instrucoes abaixo detalham o que isso significa."
      : agent.Description;

    return $"""
      === SYSTEM PROMPT ===
      You are {agent.Name}.
      Description: {description}
      """;
  }

  /// <summary>Categoria do bloco que carrega a instrucao propria do papel — o
  /// unico que a FORMA governa (RIC-213). Os demais (`guardrails`,
  /// `global-guardrails`, `project-guardrails`) seguem vindo do banco como
  /// estao.</summary>
  public const string RoleInstructionCategory = "instructions";

  /// <summary>
  /// Monta AGENT INSTRUCTIONS. Quando <paramref name="form"/> vem preenchida e o
  /// agente adotou uma forma, o bloco `instructions` e RENDERIZADO da forma +
  /// dados do agente em vez de vir do texto renderizado guardado no banco
  /// (RIC-213). Sem forma — <c>agent.PromptFormId == null</c> ou forma nao
  /// encontrada — o caminho antigo continua valendo, o que permite migrar um
  /// agente por vez sem big bang.
  ///
  /// A posicao, a ordem e o rotulo `[categoria]` sao os mesmos nos dois
  /// caminhos: so o conteudo do bloco muda de origem. E o texto da forma entra
  /// mesmo quando o bloco `instructions` NAO existe mais no agente — e assim
  /// que o modelo funciona depois que o texto renderizado antigo e removido do
  /// banco; ancorar no bloco fisico deixaria o agente sem instrucao de papel.
  /// </summary>
  public static string BuildAgentInstructionsSection(
    Agent agent,
    PromptForm? form = null,
    IReadOnlyCollection<SharedInstruction>? shared = null,
    Guid? executionProjectId = null)
  {
    var useForm = form is not null && agent.PromptFormId is not null;

    var blocks = agent.Instructions
      .Where(instruction => !IsOutputFormat(instruction))
      .Where(instruction => !useForm || !IsRoleInstruction(instruction))
      .Select(instruction => (instruction.Order, Text: $"[{instruction.Category}] {instruction.Content}"))
      .ToList();

    if (useForm)
    {
      var rendered = PromptFormRenderer.Render(agent, form!);
      if (!string.IsNullOrWhiteSpace(rendered))
        blocks.Add((RoleInstructionOrder(agent), $"[{RoleInstructionCategory}] {rendered}"));
    }

    if (shared is not null)
    {
      blocks.AddRange(shared
        .Where(instruction => instruction.AppliesTo(executionProjectId ?? agent.ProjectId))
        .Select(instruction => (instruction.Order, Text: $"[{instruction.Category}] {instruction.Content}")));
    }

    if (blocks.Count == 0)
      return string.Empty;

    var instructions = blocks.OrderBy(block => block.Order).Select(block => block.Text);

    return $"""
      === AGENT INSTRUCTIONS ===
      {string.Join("\n", instructions)}
      """;
  }

  /// <summary>Posicao da instrucao de papel entre os demais blocos. Enquanto o
  /// bloco antigo existir, herda a ordem dele para o texto nao mudar de lugar;
  /// removido o bloco, a instrucao de papel abre a secao — que e onde ela
  /// sempre esteve.</summary>
  private static int RoleInstructionOrder(Agent agent)
    => agent.Instructions.FirstOrDefault(IsRoleInstruction)?.Order ?? int.MinValue;

  private static bool IsRoleInstruction(AgentInstruction instruction)
    => instruction.Category.Equals(RoleInstructionCategory, StringComparison.OrdinalIgnoreCase);

  /// <summary>Formato dos artefatos que o agente precisa produzir, um bloco por
  /// template, rotulado pelo id do template. Vai junto do TASK (fim do prompt)
  /// e nao no bloco system: o formato e o que o modelo precisa ter mais perto na
  /// hora de escrever. Ja respeita overlay por projeto — `ScopeToProject` filtra
  /// os blocos antes daqui, entao um projeto pode especializar o formato sem
  /// tocar no template compartilhado.</summary>
  public static string BuildOutputFormatSection(Agent agent)
  {
    if (agent.Instructions.Any(IsTemplateReference))
      throw new InvalidOperationException("Referencias de template exigem carregamento assincrono da base.");

    var blocks = agent.Instructions
      .Where(IsOutputFormat)
      .OrderBy(instruction => instruction.Order)
      .Select(instruction => $"[{ExtractTemplateId(instruction.Category)}]\n{instruction.Content}")
      .ToList();

    if (blocks.Count == 0)
      return string.Empty;

    return $"""
      === OUTPUT FORMAT ===
      {string.Join("\n\n", blocks)}
      """;
  }

  private static bool IsTemplateReference(AgentInstruction instruction)
    => instruction.Category.StartsWith(OutputTemplateCategoryPrefix, StringComparison.OrdinalIgnoreCase);

  /// <summary>Resolve referencias na base a cada composicao, sem cache ou copia nas instrucoes.</summary>
  public static async Task<string> BuildOutputFormatSectionAsync(
    Agent agent, IPromptTemplateRepository? templates, Guid? executionProjectId, CancellationToken ct = default)
  {
    if (!agent.Instructions.Any(IsTemplateReference))
      return BuildOutputFormatSection(agent);

    var blocks = new List<string>();
    foreach (var instruction in agent.Instructions.Where(IsOutputFormat).OrderBy(i => i.Order))
    {
      if (!IsTemplateReference(instruction))
      {
        blocks.Add($"[{ExtractTemplateId(instruction.Category)}]\n{instruction.Content}");
        continue;
      }

      var name = instruction.Content.Trim();
      var template = templates is null ? null : await templates.GetByNameAsync(name, ct);
      if (template is null || !template.IsActive || string.IsNullOrWhiteSpace(template.Content)
          || (template.ProjectId is Guid owner && owner != executionProjectId))
        throw new InvalidOperationException($"Template de saida '{name}' ausente, inativo, vazio ou fora do projeto da execucao.");

      var label = instruction.Category[OutputTemplateCategoryPrefix.Length..];
      blocks.Add($"[{label}]\nTemplate: {template.Name} | Versao: {template.Version}\n{template.Content}");
    }

    return $"=== OUTPUT FORMAT ===\n{string.Join("\n\n", blocks)}";
  }

  /// <summary>
  /// Contrato de campos estruturados que o agente precisa emitir alem do texto.
  /// Fica junto do OUTPUT FORMAT, no fim do prompt, pela mesma razao: e o que o
  /// modelo precisa ter mais perto na hora de escrever.
  ///
  /// O reforco e preenchido quando uma tentativa anterior violou o contrato;
  /// repetir a instrucao sem dizer o que falhou costuma reproduzir o mesmo erro.
  /// </summary>
  public static string BuildStepFieldsSection(Agent agent, string? reinforcement = null)
  {
    if (agent.Fields.Count == 0)
      return string.Empty;

    var lines = agent.Fields.Select(field =>
    {
      var shape = field.Type == EAgentFieldType.List ? "lista de textos" : "texto unico";
      var obligation = field.Required ? "obrigatorio" : "opcional";
      var allowed = field.AllowedValues.Count > 0
        ? $"; valores aceitos: {string.Join(", ", field.AllowedValues)}"
        : string.Empty;
      var description = string.IsNullOrWhiteSpace(field.Description)
        ? string.Empty
        : $" — {field.Description}";
      return $"- {field.Name} ({shape}, {obligation}{allowed}){description}";
    });

    var example = agent.Fields.Select(field => field.Type == EAgentFieldType.List
      ? $"  \"{field.Name}\": [{string.Join(", ", ExampleValues(field))}]"
      : $"  \"{field.Name}\": {ExampleValues(field).First()}");

    var header = string.IsNullOrWhiteSpace(reinforcement)
      ? string.Empty
      : $"ATENCAO — a tentativa anterior nao respeitou o contrato:\n{reinforcement}\n\n";

    return $$"""
      === STEP FIELDS ===
      {{header}}Alem do texto da resposta, emita UM bloco cercado com os campos abaixo.
      O bloco e lido por codigo para decidir o proximo passo do fluxo: sem ele, o
      fluxo segue pelo caminho padrao.

      {{string.Join("\n", lines)}}

      Formato exato (o bloco deve conter apenas JSON):

      ```step-fields
      {
      {{string.Join(",\n", example)}}
      }
      ```
      """;
  }

  /// <summary>
  /// Valor de exemplo do campo no bloco `step-fields` (RIC-234).
  ///
  /// <para>O exemplo era a palavra literal <c>"valor"</c> para todo campo. Para
  /// <c>aderencia_refinamento</c>, que pede "numero de 0 a 100", isso nao ensina nada — e pior,
  /// e copiavel: um modelo que devolva <c>"aderencia_refinamento": "valor"</c> emitiu o bloco no
  /// formato certo com conteudo inutil, e o parse aceita.</para>
  ///
  /// <para>Agora sai o primeiro valor ACEITO quando o campo declara uma lista; sem lista, um
  /// marcador em <c>&lt;&gt;</c> com o nome do campo — que nao passa por valor preenchido nem
  /// no olho de quem revisa nem no do modelo.</para>
  /// </summary>
  private static IReadOnlyList<string> ExampleValues(AgentFieldSpec field)
  {
    if (field.AllowedValues.Count > 0)
      return field.AllowedValues.Take(2).Select(value => $"\"{value}\"").ToList();

    if (KnownExamples.TryGetValue(field.Name, out var known))
      return [known];

    return field.Type == EAgentFieldType.List
      ? ["\"primeiro valor\"", "\"segundo valor\""]
      : ["\"preencha com o valor real\""];
  }

  /// <summary>
  /// Exemplos PREENCHIDOS dos campos cujo formato nao se deduz do nome (RIC-234).
  ///
  /// <para>O exemplo era <c>"valor"</c>, depois <c>"&lt;aderencia_refinamento&gt;"</c> — e o
  /// modelo copiou os dois literalmente. Medido em 10/08/2026: o bloco voltou com
  /// <c>"aderencia_refinamento": "&lt;aderencia_refinamento&gt;"</c> apos TRES tentativas, o
  /// roteamento nao pode ser avaliado e a mesa redonda rodou por engano — 12,4 milhoes de
  /// tokens.</para>
  ///
  /// <para>Um exemplo com a forma exata do que se pede parece resposta pronta. Preenchido e
  /// plausivel, ele ENSINA o formato — numero puro num caso, numero + barra + justificativa no
  /// outro — e, se copiado, ao menos e um valor valido em vez de um marcador.</para>
  /// </summary>
  private static readonly IReadOnlyDictionary<string, string> KnownExamples =
    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
      ["aderencia_refinamento"] = "\"92\"",
      ["tamanho_confirmado"] =
        "\"3 | a estimativa se sustenta: dois pontos de alteracao, sem migracao nem campo novo\"",
    };

  /// <summary>`output-format:product-owner.business-context` -> `product-owner.business-context`.
  /// Sem sufixo, cai na propria categoria.</summary>
  private static string ExtractTemplateId(string category)
  {
    var separator = category.IndexOf(':');
    return separator >= 0 && separator < category.Length - 1
      ? category[(separator + 1)..]
      : category;
  }

  /// <summary>
  /// Lista as skills do agente com o que e preciso para EXECUTA-LAS, nao apenas para saber que
  /// existem.
  ///
  /// <para>Este bloco entregava uma linha por skill — nome, categoria e descricao. Nada mais.
  /// O procedimento completo (`Skill.Content`, o SKILL.md inteiro) esta no banco e nao ia; o
  /// caminho do arquivo tambem nao, embora a proveniencia do sync o guarde. O agente ficava
  /// sabendo que existe algo chamado <c>git-pr-open</c> sem ter como aciona-lo — foi uma das
  /// causas de o Pull Request nunca sair.</para>
  ///
  /// <para>O runtime aponta para a materializacao atual de Skill.Content no envelope do passo.
  /// O conteudo vem do Portal, sem depender de sincronizacao anterior da maquina. Chamadores
  /// legados sem envelope mantem a referencia sob knowledgeBasePath.</para>
  /// </summary>
  /// <param name="knowledgeBasePath">
  /// Raiz da base de conhecimento (mesmo valor do WORKSPACE). Sem ela o caminho e omitido em vez
  /// de sair pela metade: caminho relativo faz o agente procurar dentro do repositorio de
  /// destino, onde <c>.ai/</c> nao existe.
  /// </param>
  /// <param name="scope">
  /// Projeto da execucao (RIC-281). Com ele, skill de OUTRO projeto ou cujo <c>Requires</c> o
  /// projeto nao satisfaz (ex.: <c>tracker:jira</c> num projeto Linear) fica de fora, e o caminho
  /// do procedimento aponta para <c>.ai/&lt;slug&gt;/skills/</c>. Sem ele (chamador legado) vale so
  /// o filtro de ativa, e o caminho sai de <c>Provenance.SourcePath</c>.
  /// </param>
  public static async Task<string> BuildSkillsSectionAsync(
    Agent agent, ISkillRepository skillRepository, string? knowledgeBasePath = null,
    Skills.SkillScope? scope = null, string? materializedSkillsRoot = null)
  {
    if (agent.Skills.Count == 0)
      return string.Empty;

    var entries = new List<string>();

    foreach (var agentSkill in agent.Skills.Where(assignment => assignment.IsActive && (scope is null || assignment.ProjectId is null || assignment.ProjectId == scope.ProjectId)))
    {
      var skill = await skillRepository.GetByIdAsync(agentSkill.SkillId);
      if (skill is null || !skill.IsActive)
        continue;
      if (scope is not null && !Skills.SkillApplicability.IsVisibleTo(skill, scope))
        continue;

      var parameterSummary = skill.Parameters.Count == 0
        ? string.Empty
        : $"\n  Parametros: {string.Join(", ", skill.Parameters.Select(parameter => $"{parameter.Name}:{parameter.Type}"))}.";

      var procedure = string.IsNullOrWhiteSpace(skill.Content) ? string.Empty
        : string.IsNullOrWhiteSpace(materializedSkillsRoot)
          ? DescribeSkillProcedure(skill, knowledgeBasePath, scope?.ProjectSlug)
          : $"\n  Procedimento atual do Portal: {materializedSkillsRoot.TrimEnd('/', '\\')}/.agents/skills/{skill.Name}/SKILL.md";

      entries.Add($"- {skill.Name} ({skill.Category}): {skill.Description}{procedure}{parameterSummary}");
    }

    if (entries.Count == 0)
      return string.Empty;

    return $"""
      === AGENT SKILLS ===
      Estas sao as UNICAS skills disponiveis para voce. Cada uma traz o caminho do seu
      procedimento: ABRA o arquivo antes de executar a skill — a descricao diz o que ela faz,
      o arquivo diz como faze-la. Nao invente skill que nao esteja nesta lista.

      {string.Join("\n", entries)}
      """;
  }

  /// <summary>
  /// Caminho do SKILL.md sob a base de conhecimento. Com o slug do projeto (RIC-281) e
  /// <c>.ai/&lt;slug&gt;/skills/&lt;nome&gt;/SKILL.md</c>, montado por <see cref="SkillCatalogPath"/> — a
  /// mesma funcao que o sync usa para gravar, entao o prompt nunca aponta para um caminho que a
  /// sincronizacao nao produziu. Sem slug (chamador legado) cai em <c>Provenance.SourcePath</c>.
  /// </summary>
  private static string DescribeSkillProcedure(
    Domain.Aggregates.Skill.Skill skill, string? knowledgeBasePath, string? projectSlug)
  {
    if (string.IsNullOrWhiteSpace(knowledgeBasePath))
      return string.Empty;

    var source = string.IsNullOrWhiteSpace(projectSlug)
      ? skill.Provenance?.SourcePath
      : SkillCatalogPath.SkillFile(projectSlug, skill.Name);

    if (string.IsNullOrWhiteSpace(source))
      return string.Empty;

    return $"\n  Procedimento: {knowledgeBasePath.TrimEnd('/', '\\')}/{source.Replace('\\', '/')}";
  }

  /// <summary>
  /// Contexto do passo. Desde a Frente 4 (RIC-227) leva tambem o TAMANHO estimado da
  /// atividade.
  ///
  /// <para>O numero ja vinha do tracker e morria no cadastro: nenhum agente sabia se
  /// estava diante de um rename de uma palavra ou de um epico, e todos produziam no mesmo
  /// nivel de profundidade. Em 03/08, uma atividade de estimate 1 consumiu 1h59 e uma mesa
  /// redonda de quatro especialistas. E ancora, nao ordem: o Product Owner confirma ou
  /// contesta com justificativa.</para>
  /// </summary>
  public static string BuildWorkflowContextSection(
    Workflow workflow,
    WorkflowStep step,
    string sprint,
    string activity,
    decimal? estimate = null)
  {
    return $"""
      === WORKFLOW CONTEXT ===
      Workflow: {workflow.Name}
      Type: {workflow.Type}
      Context: {workflow.Context}
      Sprint: {sprint}
      Step: {step.Order}
      StepType: {step.StepType}
      Activity: {activity}
      {DescribeSize(estimate)}
      """;
  }

  /// <summary>
  /// Endereco da ENTREGA da atividade, com a instrucao de uso (RIC-227, Frente 14).
  ///
  /// <para>O agente precisa saber onde a entrega mora, e nao no meio de um texto: quando ele
  /// escreve por conta propria, e este caminho que separa documento aproveitavel de arquivo
  /// perdido num diretorio descartado ao fim da execucao.</para>
  /// </summary>
  private static string DescribeDeliverables(ExecutionWorkspaceInfo workspace)
    => string.IsNullOrWhiteSpace(workspace.DeliverablesPath)
      ? "(nao resolvido — grave em ArtifactsPath e avise no resumo)"
      : $"{workspace.DeliverablesPath}  <- ENTREGA da atividade vai aqui, nao em ArtifactsPath";

  /// <summary>
  /// Endereco da BASE DE CONHECIMENTO, com a instrucao de nao procura-la (RIC-227).
  ///
  /// <para>O agente roda dentro do repositorio de destino, onde <c>.ai/</c> nao existe. Sem o
  /// caminho dito, ele deduz a partir do diretorio corrente e sai caçando: medido em 05/08, o
  /// Product Owner tentou <c>hr-peoplebudget-management\.ai\_shared\skills</c>, levou permissao
  /// negada, glob vazio duas vezes, listou a raiz do repo e so entao achou o hub — nove chamadas
  /// de ferramenta para descobrir um caminho que o cadastro ja tinha.</para>
  /// </summary>
  private static string DescribeKnowledgeBase(ExecutionWorkspaceInfo workspace)
    => string.IsNullOrWhiteSpace(workspace.KnowledgeBasePath)
      ? "(nao resolvida — subprojeto 'AI' sem caminho local cadastrado)"
      : ResolvePathPlaceholders(
          $"{workspace.KnowledgeBasePath}  <- skills, stack e guardrails vivem AQUI "
          + "(.ai/{slug}/skills, .ai/{slug}/stack). NAO procure .ai/ dentro do RepositoryPath: "
          + "nao existe la.",
          workspace.DeliverablesPath);

  /// <summary>Linha de tamanho com a orientacao de proporcionalidade. Sem estimativa no
  /// cadastro, diz isso em vez de omitir — o agente precisa saber que esta sem ancora,
  /// nao supor que a atividade e pequena.</summary>
  private static string DescribeSize(decimal? estimate)
  {
    if (estimate is null || estimate <= 0)
      return "Tamanho: (sem estimativa no cadastro) — dimensione pelo escopo real da demanda.";

    var normalized = estimate.Value == Math.Floor(estimate.Value)
      ? ((long)estimate.Value).ToString(CultureInfo.InvariantCulture)
      : estimate.Value.ToString("0.##", CultureInfo.InvariantCulture);

    return $"Tamanho estimado: {normalized} — a profundidade da sua entrega acompanha esse numero.";
  }

  /// <summary>
  /// Diz ao agente, de forma explicita, que o refinamento JA EXISTE e que reescreve-lo nao e
  /// o trabalho deste passo (RIC-233).
  ///
  /// <para>Omitir o `OUTPUT FORMAT` tira o gabarito, mas silencio nao e instrucao: sem dizer
  /// POR QUE o gabarito sumiu, o modelo tende a inventar um formato e produzir o documento
  /// assim mesmo. Esta secao troca a omissao por uma ordem.</para>
  ///
  /// <para>A preparacao das branches continua sendo deste passo. E o unico que sabe QUAIS
  /// repositorios serao tocados, e branch em repo que ninguem vai mexer e lixo — o caminho
  /// curto corta a redacao do documento, nao a preparacao do terreno.</para>
  /// </summary>
  public static string BuildRefinementReadySection(string? deliverablesPath)
  {
    var location = string.IsNullOrWhiteSpace(deliverablesPath)
      ? "na pasta de entregas da atividade"
      : deliverablesPath;

    return $"""
      === REFINAMENTO JA PUBLICADO ===
      O pacote SDD desta atividade JA EXISTE e foi avaliado como aderente. Ele esta em:
      {location}

      NAO reescreva o refinamento. NAO produza technical-refinement.md nem
      requirements-bdd.md: `tecnico.md` (ou `spec.md` e `plan.md` legados) ja cobre esse conteudo, e um segundo
      documento cria duas fontes de verdade que divergem no primeiro ajuste.

      O trabalho DESTE passo e:
      1. Ler o pacote e confirmar que ele cobre a demanda — se NAO cobrir, diga o que falta
         e atribua a aderencia real; e assim que o fluxo volta ao caminho completo.
      2. Declarar o impacto: quais subprojetos e se ha backend, frontend ou ambos.
      3. Preparar as branches nos repositorios que voce declarou impactados.
      4. Emitir os campos estruturados do contrato.
      """;
  }

  /// <summary>
  /// Lista o que existe na pasta da atividade (RIC-233).
  ///
  /// <para>Tres das 57 voltas do SystemsArchitect em 09/08/2026 foram <c>ls</c>, <c>ls -la</c>
  /// e <c>wc -l *.md</c> — a 90 mil tokens cada, para obter uma lista de nomes e tamanhos. Aqui
  /// a mesma lista custa ~200 tokens e vai cacheada. E a troca que os numeros vem pedindo:
  /// contexto no prompt e barato, decidir agir e caro.</para>
  ///
  /// <para>O tamanho vai junto porque e o que o agente usa para decidir o que abre: um
  /// `spec.md` de 10 KB e um `entrega.md` de 2 KB pedem tratamento diferente.</para>
  ///
  /// <para><b>Lista cortada e anunciada.</b> Truncar em silencio faz o agente concluir que viu
  /// tudo e parar de procurar o que falta — seria trocar tres voltas por um erro pior que
  /// elas.</para>
  /// </summary>
  public static string BuildActivityArtifactsSection(
    string? deliverablesPath, ActivityArtifacts artifacts)
  {
    if (artifacts.Entries.Count == 0)
      return string.Empty;

    var lines = artifacts.Entries.Select(entry =>
      $"  {entry.Name,-34} {entry.Bytes,10:N0} bytes");

    var truncated = artifacts.Truncated
      ? $"\n  ... e mais {artifacts.Total - artifacts.Entries.Count} arquivo(s) NAO listado(s) aqui."
      : string.Empty;

    return $"""
      === ARTEFATOS DA ATIVIDADE ===
      Ja existem em {deliverablesPath}:
      {string.Join("\n", lines)}{truncated}

      A lista e completa quanto aos nomes: nao precisa listar a pasta. Nada foi lido para
      voce — abra com suas ferramentas apenas o que for usar.
      """;
  }

  public static string BuildProjectContextSection(IReadOnlyCollection<string> projects)
  {
    if (projects.Count == 0)
      return string.Empty;

    var joinedProjects = string.Join(", ", projects);
    var trimmed = joinedProjects.Length <= MaxProjectContextChars
      ? joinedProjects
      : joinedProjects[..MaxProjectContextChars];

    return $"""
      === PROJECTS ===
      {trimmed}
      """;
  }

  public static async Task<string> BuildKnowledgeSectionAsync(
    IRagRetriever knowledgeRetrievalService,
    string activity,
    IReadOnlyCollection<string> projects,
    int tokenBudget,
    User? user,
    ILogger logger,
    CancellationToken ct,
    string? activityContext = null,
    bool required = false)
  {
    try
    {
      var results = await knowledgeRetrievalService.SearchAsync(
        new KnowledgeSearchRequest(
          string.IsNullOrWhiteSpace(activityContext) ? activity : $"{activity}\n{Truncate(activityContext, 4000)}",
          projects,
          ModuleScope: null,
          TopK: 5,
          DocumentType: ERAGDocumentType.Documentation,
          UserIdOrEmail: user?.PrimaryEmail ?? user?.Id.Value.ToString(),
          BypassCache: required),
        ct);

      if (results.Count == 0)
        return required
          ? "=== RELEVANT KNOWLEDGE ===\nRetrievalStatus: no_matches\nConsulta realizada sem trechos relevantes. Nao afirmar que documentos foram validados; consultar as fontes da atividade e registrar lacunas."
          : string.Empty;

      var maxChars = Math.Max(1200, tokenBudget * 4 / 3);
      var currentChars = 0;
      var entries = new List<string>();

      foreach (var result in results)
      {
        var entry =
          $"[Lane: {result.Lane}, Source: {result.Source}, Mode: {result.Metadata?.GetValueOrDefault("searchType") ?? "unspecified"}, Score: {result.Score:F2}, Confidence: {result.Confidence:F2}, Freshness: {result.Freshness:F2}, Approved: {result.HumanApproved}]\n{result.Content}";

        if (currentChars + entry.Length > maxChars)
        {
          var remaining = maxChars - currentChars;
          if (remaining <= 0)
            break;

          entry = Truncate(entry, remaining);
        }

        entries.Add(entry);
        currentChars += entry.Length;

        if (currentChars >= maxChars)
          break;
      }

      if (entries.Count == 0)
        return string.Empty;

      return $"""
        === RELEVANT KNOWLEDGE ===
        {string.Join("\n---\n", entries)}
        """;
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch (Exception ex)
    {
      logger.LogWarning(ex, "Knowledge retrieval failed during prompt building for activity {Activity}.", activity);
      if (required)
        throw new InvalidOperationException($"Falha na recuperacao obrigatoria de conhecimento antes da atividade {activity}.", ex);
      return string.Empty;
    }
  }

  /// <param name="includeRepositoryIndex">
  /// Emite o indice de arquivos do repositorio. Falso para agentes de NEGOCIO (RIC-234): o
  /// indice do ProductOwner listava 25 arquivos `.cs` para um papel cujo guardrail proibe
  /// propor solucao tecnica. O bloco `WORKSPACE` continua indo — ele precisa saber onde
  /// gravar a entrega.
  /// </param>
  public static async Task<string> BuildRepositoryContextSectionAsync(
    IRepositoryContextProvider repositoryContextProvider,
    ExecutionWorkspaceInfo? workspace,
    string activity,
    IReadOnlyCollection<string> projects,
    ILogger logger,
    CancellationToken ct,
    bool includeRepositoryIndex = true,
    bool required = false)
  {
    if (workspace is null)
      return string.Empty;

    var sections = new List<string>
    {
      $"""
        === WORKSPACE ===
        RootPath: {workspace.RootPath}
        RepositoryPath: {workspace.RepositoryPath}
        WorkingBranch: {workspace.WorkingBranch}
        DeliverablesPath: {DescribeDeliverables(workspace)}
        KnowledgeBasePath: {DescribeKnowledgeBase(workspace)}
        ArtifactsPath: {workspace.ArtifactsPath}
        LogsPath: {workspace.LogsPath}
        """
    };

    if (!includeRepositoryIndex)
      return string.Join("\n\n", sections);

    try
    {
      var repositoryIndex = await repositoryContextProvider.BuildContextAsync(workspace, activity, projects, ct);
      if (!string.IsNullOrWhiteSpace(repositoryIndex))
      {
        sections.Add($"""
          === REPOSITORY INDEX ===
          Arquivos do RepositoryPath com maior aderencia a esta atividade. Sao PISTAS, nao
          conteudo: nada aqui foi lido para voce. Abra com suas ferramentas apenas o que
          precisar, e procure alem desta lista quando ela nao bastar.
          {repositoryIndex}
          """);
      }
      else if (required)
        sections.Add("=== REPOSITORY INDEX ===\nRetrievalStatus: no_matches\nNenhum arquivo relevante recuperado. Abrir o codigo atual com as ferramentas da CLI antes de propor alteracoes.");
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch (Exception ex)
    {
      logger.LogWarning(ex, "Repository context retrieval failed for workspace {Workspace}.", workspace.RepositoryPath);
      if (required) throw new InvalidOperationException("Falha na consulta obrigatoria ao codigo antes da geracao.", ex);
    }

    return string.Join("\n\n", sections);
  }

  /// <summary>Quanto da entrega anterior segue no prompt quando ela ja esta em disco: o
  /// bastante para o agente saber do que se trata e decidir se abre o arquivo.</summary>
  public const int PreviousOutputPreviewChars = 1500;

  /// <summary>
  /// Saida do passo anterior. Quando a entrega ja foi materializada em disco
  /// (<paramref name="previousArtifactPath"/>), o handoff e POR REFERENCIA: vai o caminho e um
  /// trecho inicial, nao o texto inteiro (RIC-227, Frente 14).
  ///
  /// <para>Medido na rodada de 04/08: a saida anterior sozinha ocupava cerca de 10% de um
  /// envelope de 43 mil caracteres, e era recopiada a cada passo e a cada invocacao da mesa
  /// redonda — para um conteudo que ja estava gravado, inteiro, num arquivo que o agente sabe
  /// abrir. Sem artefato em disco o texto continua indo por inteiro: referenciar um arquivo que
  /// nao existe seria trocar contexto por uma ida em falso.</para>
  /// </summary>
  /// <param name="previousStepOutput">Texto produzido pelo passo anterior.</param>
  /// <param name="previousArtifactPath">Arquivo onde essa entrega ja esta gravada, se houver.</param>
  public static string BuildChainContextSection(
    string? previousStepOutput,
    string? previousArtifactPath = null)
  {
    if (string.IsNullOrWhiteSpace(previousStepOutput))
      return string.Empty;

    if (string.IsNullOrWhiteSpace(previousArtifactPath))
    {
      return $"""
        === PREVIOUS STEP OUTPUT ===
        {previousStepOutput}
        """;
    }

    if (previousStepOutput.Length <= PreviousOutputPreviewChars)
    {
      return $"""
        === PREVIOUS STEP OUTPUT ===
        Entrega do passo anterior gravada em: {previousArtifactPath}
        {previousStepOutput}
        """;
    }

    return $"""
      === PREVIOUS STEP OUTPUT ===
      Entrega do passo anterior gravada em: {previousArtifactPath}
      Abaixo vao apenas os primeiros {PreviousOutputPreviewChars} caracteres. Precisou do
      restante? Abra o arquivo — ele esta completo la.
      {Truncate(previousStepOutput, PreviousOutputPreviewChars)}
      """;
  }

  /// <summary>
  /// Feedback do verificador quando o step foi alcancado por uma aresta de
  /// retorno de loop de qualidade. Fica proximo do TASK porque muda o que o
  /// agente precisa corrigir nesta reexecucao; sem ele, a nova iteracao
  /// reproduz a saida anterior.
  /// </summary>
  public static string BuildIterationFeedbackSection(string? iterationFeedback)
  {
    if (string.IsNullOrWhiteSpace(iterationFeedback))
      return string.Empty;

    return $"""
      === OBSERVACAO DE QUEM APROVOU O PASSO ANTERIOR ===
      {iterationFeedback}

      Se o texto acima aponta algo a corrigir, corrija antes de reentregar. Se e apenas um
      registro da aprovacao, siga o seu trabalho normalmente.
      """;
  }

  /// <summary>Quanto do contexto da issue segue no TASK quando o SDD ja esta em disco: o
  /// bastante para o agente saber do que se trata e decidir se abre os arquivos.</summary>
  public const int ActivityContextPreviewChars = 1200;

  /// <param name="sddPath">
  /// Pasta do pacote SDD, quando ele existe (RIC-234, item 5). Preenchida, o contexto da issue
  /// vai RESUMIDO e o agente e mandado ler os arquivos.
  ///
  /// <para>O `Context` carrega a descricao inteira do tracker, em markup do proprio tracker —
  /// 27.469 caracteres (49,7% do prompt) na execucao de 09/08/2026, a unica secao grande sem
  /// teto. Quando o SDD existe, esse texto e a versao NAO refinada do que `spec.md` e `plan.md`
  /// ja dizem melhor: mandar os dois e pagar duas vezes pela mesma informacao e ainda deixar o
  /// agente escolher qual seguir.</para>
  ///
  /// <para>Resumo em vez de omissao: sem nenhum contexto o agente abriria os arquivos so para
  /// descobrir do que a atividade trata, e leitura de arquivo custa uma volta.</para>
  /// </param>
  public static string BuildTaskSection(
    string activity,
    string activityContext,
    IReadOnlyCollection<string> projects,
    ExecutionWorkspaceInfo? workspace,
    string? sddPath = null)
  {
    var context = string.IsNullOrWhiteSpace(sddPath)
      ? activityContext
      : $"""
        {Truncate(activityContext, ActivityContextPreviewChars)}

        O refinamento COMPLETO desta atividade esta em {sddPath}. Leia `tecnico.md`: escopo,
        alteracoes, tarefas e testes. Sem ele, leia `spec.md`, `plan.md` e `tasks.md` legados. Leia de la o que
        precisar: o texto acima e so o inicio da descricao original da issue, que o refinamento
        ja substituiu.
        """;

    return $"""
      === TASK ===
      Activity: {activity}
      Context: {context}
      Projects: {string.Join(", ", projects)}
      RepositoryPath: {workspace?.RepositoryPath ?? "n/a"}
      WorkingBranch: {workspace?.WorkingBranch ?? "n/a"}
      """;
  }

  public static string Truncate(string value, int maxChars)
  {
    if (string.IsNullOrWhiteSpace(value) || value.Length <= maxChars)
      return value;

    return $"{value[..Math.Max(0, maxChars - 3)]}...";
  }
}
