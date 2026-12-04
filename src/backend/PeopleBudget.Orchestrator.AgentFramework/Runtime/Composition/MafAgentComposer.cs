using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptForm;
using PeopleBudget.Orchestrator.Domain.Aggregates.SharedInstruction;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Composition;

/// <summary>
/// Composer da rota MAF sobre a fonte canonica de secoes
/// (<see cref="PromptSections"/>): instructions + mensagens nativas M.E.AI.
/// Rota VIVA e unica — o PromptBuilder foi removido e este tipo e resolvido via
/// DI por WorkflowStepRuntimeService e GroupChatStepExecutor. O texto e
/// protegido pelo golden `cli-prompt.maf-route.approved.txt`.
/// </summary>
public class MafAgentComposer : IMafAgentComposer
{
  private readonly IRagRetriever _knowledgeRetrievalService;
  private readonly ISkillRepository _skillRepository;
  private readonly IMcpContextCollector _mcpContextCollector;
  private readonly IRepositoryContextProvider _repositoryContextProvider;
  private readonly IPromptFormRepository? _promptFormRepository;
  private readonly IPromptTemplateRepository? _promptTemplateRepository;
  private readonly IRagUserContext? _ragUserContext;
  private readonly ISharedInstructionRepository? _sharedInstructionRepository;
  private readonly IProjectRepository? _projects;
  private readonly Application.Interfaces.Capabilities.IProjectCapabilityProfileResolver? _projectCapabilities;
  private readonly ILogger<MafAgentComposer> _logger;

  public MafAgentComposer(
    IRagRetriever knowledgeRetrievalService,
    ISkillRepository skillRepository,
    IMcpContextCollector mcpContextCollector,
    IRepositoryContextProvider repositoryContextProvider,
    ILogger<MafAgentComposer> logger,
    IPromptFormRepository? promptFormRepository = null,
    ISharedInstructionRepository? sharedInstructionRepository = null,
    IProjectRepository? projects = null,
    Application.Interfaces.Capabilities.IProjectCapabilityProfileResolver? projectCapabilities = null,
    IPromptTemplateRepository? promptTemplateRepository = null,
    IRagUserContext? ragUserContext = null)
  {
    _knowledgeRetrievalService = knowledgeRetrievalService;
    _skillRepository = skillRepository;
    _mcpContextCollector = mcpContextCollector;
    _repositoryContextProvider = repositoryContextProvider;
    _promptFormRepository = promptFormRepository;
    _promptTemplateRepository = promptTemplateRepository;
    _ragUserContext = ragUserContext;
    _sharedInstructionRepository = sharedInstructionRepository;
    _projects = projects;
    _projectCapabilities = projectCapabilities;
    _logger = logger;
  }

  /// <summary>Escopo de skills do projeto da execucao (RIC-281). Nulo quando o projeto nao e
  /// conhecido ou as dependencias nao foram injetadas: o prompt segue sem recorte, como antes.
  /// Falha de leitura tambem vira nulo — recortar errado e pior que nao recortar.</summary>
  private async Task<Application.Services.Skills.SkillScope?> ResolveSkillScopeAsync(
    Guid? executionProjectId, CancellationToken ct)
  {
    if (executionProjectId is not { } projectId || _projects is null)
      return null;

    try
    {
      var project = await _projects.GetByIdAsync(new Domain.ValueObjects.ProjectId(projectId), ct);
      if (project is null || string.IsNullOrWhiteSpace(project.Slug))
        return null;

      var profile = _projectCapabilities is null
        ? Domain.ValueObjects.UserCapabilityProfile.Empty
        : await _projectCapabilities.ResolveAsync(projectId, ct);
      return new Application.Services.Skills.SkillScope(projectId, project.Slug, profile);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Falha ao resolver o escopo de skills do projeto {ProjectId}; prompt sem recorte por projeto.", projectId);
      return null;
    }
  }

  /// <summary>Carrega os blocos compartilhados que valem para o projeto da
  /// execucao. Sem os guardrails globais, a composicao e interrompida antes
  /// da recuperacao de contexto e de qualquer chamada ao modelo.</summary>
  private async Task<IReadOnlyCollection<SharedInstruction>?> LoadSharedInstructionsAsync(
    Agent agent, Guid? executionProjectId, CancellationToken ct)
  {
    if (_sharedInstructionRepository is null)
      return null;

    try
    {
      var projectId = executionProjectId ?? agent.ProjectId;
      var instructions = await _sharedInstructionRepository.ListForProjectAsync(projectId, ct);
      if (!instructions.Any(i => i.Category.Equals("global-guardrails", StringComparison.OrdinalIgnoreCase)
          && i.AppliesTo(projectId) && !string.IsNullOrWhiteSpace(i.Content)))
        throw new InvalidOperationException("Guardrails globais obrigatorios ausentes, inativos ou vazios.");
      return instructions;
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested)
    {
      throw;
    }
    catch (Exception ex)
    {
      _logger.LogError(
        ex,
        "Falha ao carregar as instrucoes compartilhadas do agente {Agent} (projeto {ProjectId}). " +
        "A composicao foi interrompida; nenhum modelo deve receber um prompt sem os guardrails compartilhados.",
        agent.Name, executionProjectId ?? agent.ProjectId);
      throw new InvalidOperationException("Falha ao carregar instrucoes e guardrails compartilhados; composicao interrompida.", ex);
    }
  }

  /// <summary>Carrega a FORMA que o agente adotou (RIC-213). Falha de leitura
  /// NAO derruba a execucao: cai no caminho antigo (texto renderizado no banco)
  /// e registra o motivo — um problema de infraestrutura na forma nao pode
  /// impedir o agente de rodar.</summary>
  private async Task<PromptForm?> LoadPromptFormAsync(
    Agent agent, bool shortPath, CancellationToken ct)
  {
    var formId = agent.ResolvePromptForm(shortPath);

    if (formId is null || _promptFormRepository is null)
      return null;

    try
    {
      var form = await _promptFormRepository.GetByIdAsync(formId, ct);
      if (form is null)
      {
        _logger.LogWarning(
          "Agente {Agent} referencia a forma de prompt {FormId}, que nao foi encontrada. " +
          "Usando o texto renderizado guardado no agente.",
          agent.Name, agent.PromptFormId.Value);
      }

      return form;
    }
    catch (Exception ex)
    {
      _logger.LogWarning(
        ex,
        "Falha ao carregar a forma de prompt {FormId} do agente {Agent}. " +
        "Usando o texto renderizado guardado no agente.",
        agent.PromptFormId.Value, agent.Name);
      return null;
    }
  }

  public async Task<ComposedAgentContext> ComposeAsync(
    Agent agent,
    WorkflowAggregate workflow,
    WorkflowStep step,
    string activity,
    string activityContext,
    string sprint,
    List<string> projects,
    string? previousStepOutput,
    ExecutionWorkspaceInfo? workspace = null,
    CancellationToken ct = default,
    User? user = null,
    string? contractReinforcement = null,
    string? iterationFeedback = null,
    decimal? estimate = null,
    string? previousStepArtifactPath = null,
    bool refinementAllowsShortPath = false,
    Application.Models.Execution.ActivityArtifacts? artifacts = null,
    Guid? executionProjectId = null)
  {
    var shortPath = refinementAllowsShortPath && agent.PromptFormIdWhenRefined is not null;
    Application.Services.ExecutionProgressScope.Current?.SetActiveAgent(agent.Name);
    Application.Services.ExecutionProgressScope.Current?.SetPhase("LoadingInstructions");
    if (_ragUserContext is not null) _ragUserContext.ProjectId = executionProjectId;
    if (_ragUserContext is not null && user is not null)
      _ragUserContext.UserIdOrEmail = user.PrimaryEmail ?? user.Id.Value.ToString();

    var normalizedProjects = PromptSections.NormalizeProjects(projects);
    var promptForm = await LoadPromptFormAsync(agent, shortPath, ct);
    var sharedInstructions = await LoadSharedInstructionsAsync(agent, executionProjectId, ct);
    var skillScope = await ResolveSkillScopeAsync(executionProjectId, ct);
    if (executionProjectId is not null && _projects is not null && skillScope is null)
      throw new InvalidOperationException("Projeto da execucao indisponivel para consultar o conhecimento com escopo seguro.");
    if (normalizedProjects.Count == 0 && skillScope is not null)
      normalizedProjects.Add(skillScope.ProjectSlug);
    var hasRenderedRole = promptForm is not null && promptForm.Sections.Any(section =>
      section.Key.Equals("papel", StringComparison.OrdinalIgnoreCase)
      && (section.IsSlot
        ? agent.SectionData.TryGetValue(section.Key, out var role) && !string.IsNullOrWhiteSpace(role)
        : !string.IsNullOrWhiteSpace(section.Template)));

    var systemSections = new List<string>
    {
      hasRenderedRole
        ? string.Empty
        : PromptSections.ResolvePlaceholders(
          PromptSections.BuildSystemSection(agent, shortPath), activity, normalizedProjects),
      PromptSections.ResolvePathPlaceholders(
        PromptSections.ResolvePlaceholders(
          PromptSections.BuildAgentInstructionsSection(agent, promptForm, sharedInstructions, executionProjectId),
          activity, normalizedProjects),
        workspace?.DeliverablesPath),
      await PromptSections.BuildSkillsSectionAsync(agent, _skillRepository, workspace?.KnowledgeBasePath, skillScope, workspace?.RootPath)
    };

    var userSections = new List<string>
    {
      PromptSections.BuildWorkflowContextSection(workflow, step, sprint, activity, estimate),
      PromptSections.BuildProjectContextSection(normalizedProjects)
    };

    var retrievalProjects = skillScope is null ? normalizedProjects : new List<string> { skillScope.ProjectSlug };
    Application.Services.ExecutionProgressScope.Current?.SetPhase("RetrievingKnowledge");
    userSections.Add(await PromptSections.BuildKnowledgeSectionAsync(
      _knowledgeRetrievalService, activity, retrievalProjects,
      PromptSections.KnowledgeTokenBudget, user, _logger, ct, activityContext, required: true));

    Application.Services.ExecutionProgressScope.Current?.SetPhase("IndexingRepository");
    userSections.Add(await PromptSections.BuildRepositoryContextSectionAsync(
      _repositoryContextProvider, workspace, $"{activity}\n{PromptSections.Truncate(activityContext, 4000)}", normalizedProjects, _logger, ct,
      includeRepositoryIndex: !IsBusinessAgent(agent), required: true));

    if (artifacts is not null)
    {
      userSections.Add(PromptSections.BuildActivityArtifactsSection(
        workspace?.DeliverablesPath, artifacts));
    }

    if (shortPath)
      userSections.Add(PromptSections.BuildRefinementReadySection(workspace?.DeliverablesPath));

    Application.Services.ExecutionProgressScope.Current?.SetPhase("CollectingTools");
    var mcpContext = await _mcpContextCollector.CollectAsync(
      agent, step, activity, activityContext, normalizedProjects, workspace, user, ct);
    if (!string.IsNullOrWhiteSpace(mcpContext.Section))
      userSections.Add(mcpContext.Section);

    userSections.Add(PromptSections.BuildChainContextSection(previousStepOutput, previousStepArtifactPath));
    userSections.Add(PromptSections.BuildIterationFeedbackSection(iterationFeedback));

    if (!shortPath)
    {
      userSections.Add(PromptSections.ResolvePlaceholders(
        await PromptSections.BuildOutputFormatSectionAsync(agent, _promptTemplateRepository, executionProjectId, ct),
        activity, normalizedProjects));
    }

    Application.Services.ExecutionProgressScope.Current?.SetPhase("BuildingPrompt");
    AppendTaskThenFieldContract(
      userSections, agent, activity, activityContext, normalizedProjects, workspace, contractReinforcement,
      HasSddPackage(artifacts) ? workspace?.DeliverablesPath : null);

    var instructions = string.Join("\n\n", systemSections.Where(section => !string.IsNullOrWhiteSpace(section)));
    var contentSections = userSections.Where(section => !string.IsNullOrWhiteSpace(section)).ToList();
    var messages = contentSections
      .Select(section => new ChatMessage(ChatRole.User, section))
      .ToList();
    var estimatedTokens = PromptSections.EstimateTokens(instructions, string.Join("\n\n", contentSections));

    LogSectionBreakdown(agent, step, systemSections, userSections, estimatedTokens);

    return new ComposedAgentContext(instructions, messages, estimatedTokens, mcpContext.Invocations);
  }

  /// <summary>
  /// Registra o peso de CADA secao do prompt, por step.
  ///
  /// <para>Existe porque o total nao diz onde doi. Em 08/09/2026 mediu-se 208 mil tokens num
  /// unico step, e a suspeita recaiu sobre a busca semantica — que na verdade responde por
  /// cerca de 434 tokens (5 trechos de ~347 caracteres), 0,2% do prompt. Duas secoes NAO tem
  /// teto nenhum: o indice do repositorio e as instrucoes do agente. Sem esta quebra por
  /// secao, cortar custo vira tentativa e erro no lugar errado.</para>
  ///
  /// <para>Sai em Information, nao Debug: e numero de operacao, nao de investigacao — quem
  /// paga a conta precisa ve-lo sem religar log.</para>
  /// </summary>
  /// <param name="agent">Agente do step.</param>
  /// <param name="step">Step em composicao.</param>
  /// <param name="systemSections">Secoes de instrucao.</param>
  /// <param name="userSections">Secoes de conteudo.</param>
  /// <param name="estimatedTokens">Total estimado ja calculado.</param>
  private void LogSectionBreakdown(
    Agent agent,
    WorkflowStep step,
    IReadOnlyList<string> systemSections,
    IReadOnlyList<string> userSections,
    int estimatedTokens)
  {
    if (!_logger.IsEnabled(LogLevel.Information))
      return;

    var todas = systemSections.Concat(userSections)
      .Where(secao => !string.IsNullOrWhiteSpace(secao))
      .Select(secao => new { Nome = SectionLabel(secao), Chars = secao.Length })
      .GroupBy(x => x.Nome)
      .Select(g => new { Nome = g.Key, Chars = g.Sum(x => x.Chars) })
      .OrderByDescending(x => x.Chars)
      .ToList();

    var totalChars = todas.Sum(x => x.Chars);
    var detalhe = string.Join(" | ", todas.Select(x =>
      $"{x.Nome}={x.Chars}c({(totalChars == 0 ? 0 : x.Chars * 100 / totalChars)}%)"));

    _logger.LogInformation(
      "Prompt montado. Agent={Agent} Step={Step} Tokens~{Tokens} Chars={Chars} :: {Detalhe}",
      agent.Name, step.Order, estimatedTokens, totalChars, detalhe);
  }

  /// <summary>
  /// Nome da secao a partir do proprio texto: o titulo que abre cada bloco.
  /// Evita reescrever a montagem inteira so para etiquetar, ao custo de depender do formato
  /// do titulo — se ele mudar, o rotulo degrada, o numero continua certo.
  /// </summary>
  /// <param name="secao">Texto da secao.</param>
  /// <returns>Rotulo curto para o log.</returns>
  private static string SectionLabel(string secao)
  {
    var span = secao.AsSpan();
    var fim = span.IndexOfAny('\n', '\r');
    var titulo = (fim > 0 ? span[..fim] : span).ToString().Trim();

    titulo = titulo.Trim('=', '#', ' ', ':');
    if (titulo.Length == 0) return "sem-titulo";

    return titulo.Length <= 28 ? titulo : titulo[..28];
  }

  /// <summary>
  /// Fecha o prompt na ordem TAREFA -> CONTRATO DE CAMPOS (RIC-227, Frente 8).
  ///
  /// <para>Ate 03/08 o contrato vinha antes, e a secao de tarefa que o seguia carrega o texto
  /// inteiro da issue — mais de dez mil caracteres. O resultado foi medido: ProductOwner, mesa
  /// redonda e Arquiteto, tres agentes seguidos, terminaram sem emitir o bloco
  /// <c>step-fields</c>. Sem campo emitido o fluxo nao roteia — a rota de atalho do PO nunca
  /// chegou a ser avaliada e a mesa redonda consumiu uma hora que o proprio Arquiteto depois
  /// classificou como dispensavel (aderencia 92 de 100).</para>
  ///
  /// <para>A regra que o codigo LE fica por ultimo, imediatamente antes de o agente responder.</para>
  /// </summary>
  /// <summary>
  /// Ha pacote SDD na pasta da atividade? (RIC-234, item 5)
  ///
  /// <para>Ancora em <c>spec.md</c>: e o documento que define o que precisa existir, e um pacote
  /// sem ele nao substitui a descricao da issue. Vale para QUALQUER agente, nao so os do caminho
  /// curto — quem mais sofria com o `Context` inteiro era justamente o FrontendSpecialist, que
  /// nao tem forma curta.</para>
  /// </summary>
  /// <summary>
  /// Agentes cujo trabalho e de NEGOCIO, nao de codigo (RIC-234).
  ///
  /// <para>O `REPOSITORY INDEX` do ProductOwner listava 25 arquivos `.cs` e o
  /// `RELEVANT KNOWLEDGE` trazia `Startup.cs`, `MediatorModule` e registro de repositorios —
  /// para um agente cujo proprio guardrail diz <i>"Negocio, nao tecnica: nao propor solucao
  /// tecnica (endpoints, classes, queries, schema)"</i>. Entregavamos exatamente o que
  /// proibimos ele de usar, e ainda pagavamos os tokens.</para>
  ///
  /// <para>Lista fixa e curta de proposito: e uma caracteristica do PAPEL, nao configuracao.
  /// Um agente novo que precise do mesmo tratamento entra aqui numa linha, com o motivo
  /// visivel — melhor que um campo no banco que ninguem sabe por que existe.</para>
  /// </summary>
  private static bool IsBusinessAgent(Agent agent)
    => agent.Name is "ProductOwner" or "ProductOwnerFinal" or "RequirementsAnalyst";

  private static bool HasSddPackage(Application.Models.Execution.ActivityArtifacts? artifacts)
    => artifacts is not null
       && artifacts.Entries.Any(entry =>
            entry.Name.Equals("tecnico.md", StringComparison.OrdinalIgnoreCase)
            || entry.Name.Equals("spec.md", StringComparison.OrdinalIgnoreCase));

  private static void AppendTaskThenFieldContract(
    List<string> userSections,
    Agent agent,
    string activity,
    string activityContext,
    IReadOnlyCollection<string> projects,
    ExecutionWorkspaceInfo? workspace,
    string? contractReinforcement,
    string? sddPath)
  {
    userSections.Add(PromptSections.BuildTaskSection(
      activity, activityContext, projects, workspace, sddPath));
    userSections.Add(PromptSections.BuildStepFieldsSection(agent, contractReinforcement));
  }
}
