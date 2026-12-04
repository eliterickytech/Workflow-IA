using System.Text;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Shared.Text;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>
/// SessionStart — injeta o contexto do usuario vindo do banco (RIC-236): equipes,
/// projetos acessiveis, qual esta ativo, subprojetos com o caminho local de cada um e
/// os workflows que ele pode escolher.
///
/// <para>Existe porque o bootstrap era estatico: a lista de produtos vivia hardcoded no
/// <c>AGENTS.md</c> secao 0 e crescia por edicao manual a cada produto novo, enquanto o
/// catalogo de workflows chegava numa chamada separada e sem recorte por projeto. Com o
/// contexto injetado, o <c>AGENTS.md</c> passa a perguntar a partir de dado, e produto
/// novo aparece na sessao sem tocar em arquivo nenhum.</para>
///
/// <para>Desde a RIC-280 o bloco tambem diz se o <c>AGENTS.md</c> em disco e a versao que o
/// banco tem para o projeto ativo. O hook so COMPARA (hash canonico local x hash do banco) e
/// avisa; quem escreve o arquivo e a Sincronizacao do Ambiente, por acao da pessoa. Um hook
/// que escrevesse em disco seria exatamente a sincronizacao automatica que a RIC-264 e a
/// RIC-280 proibiram.</para>
///
/// <para>Falha NAO vira silencio nem lista vazia (disciplina da RIC-180): sem sessao ou
/// com a API fora, o bloco injetado diz o MOTIVO e manda perguntar. O contrario seria
/// pior que nao injetar nada — o agente ofereceria "voce nao tem projeto nenhum" como se
/// fosse a verdade do banco.</para>
///
/// <para>Tambem faz a primeira pergunta da sessao: "Deseja utilizar o harness?". A pergunta vem
/// com o id da sessao ja nos dois comandos (<c>harness on</c> e <c>harness off</c>), porque so o
/// hook recebe esse id da CLI; o modelo nao tem outro jeito de saber qual e. Sessao disparada pelo
/// Portal ou pelo Worker nao pergunta: ela ja e harness ligado. Enquanto a pergunta esta aberta o
/// hook so pergunta, sem chamar a API: o contexto do banco chega com o <c>harness on</c>, que roda
/// este hook de novo ja no modo ligado. Com o harness desligado o hook nao
/// chama a API e injeta so o aviso de sessao sem orquestrador, em todo SessionStart: sem bloco
/// nenhum, uma sessao retomada ou compactada leria no AGENTS.md que falta o token e pararia.</para>
/// </summary>
public sealed class SessionContextHook(
  IOrchestratorApi api,
  IMessageTemplates templates,
  IActiveProjectStore? activeProject = null,
  IWorkspace? workspace = null,
  HarnessModeResolver? harness = null,
  Func<string, bool, string>? installedBootstrap = null) : IHook
{

  public string Name => "session_context";

  /// <summary>
  /// Le o contexto, GRAVA o projeto ativo e injeta o bloco. A gravacao existe porque o slug
  /// resolve <c>data/{slug}/out</c>, <c>data/{slug}/memory</c> e <c>.ai/{slug}</c>: sem ela o
  /// resto do sistema caia num default compilado e escrevia nas pastas do produto mesmo com a
  /// sessao logada em outro projeto.
  /// </summary>
  /// <param name="payload">Payload do harness (nao usado: o contexto vem da API).</param>
  public HookDecision Execute(HookPayload payload)
  {
    if (harness is not null && !harness.IsPortalLaunched && string.IsNullOrWhiteSpace(payload.SessionId))
      return HookDecision.Context(
        "CONTEXTO DA SESSAO indisponivel: o hook nao recebeu o ID original da sessao. Nao execute harness on/off nem a atividade. Confira o hook de inicio sincronizado e abra uma nova conversa; nao invente um ID.",
        eventName: "SessionStart");

    if (harness is not null && harness.Resolve(payload.SessionId) == Domain.Harness.EHarnessMode.Off)
      return HookDecision.Context(
        TemplateText.Substitute(
          templates.Load(Name, "context-harness-off"),
          ("SESSION", Domain.Harness.HarnessSessionKey.Of(payload.SessionId))),
        eventName: "SessionStart");

    if (HarnessQuestion(payload.SessionId) is { } pending)
      return HookDecision.Context(installedBootstrap?.Invoke(pending, false) ?? pending, eventName: "SessionStart");

    var result = api.GetSessionContext();

    if (result.Context?.ActiveProject is { } active && !string.IsNullOrWhiteSpace(active.Slug))
      activeProject?.Save(active.Slug, active.Id);

    var text = Format(result);
    if (result.IsAvailable && result.Context is not null && workspace is not null)
      text += "\n" + FormatBootstrapStatus(result.Context, fileName => ReadLocal(workspace, fileName));

    var output = TemplateText.Substitute(templates.Load(Name, "context-session"), ("CONTEXT", text));
    return HookDecision.Context(installedBootstrap?.Invoke(output, result.IsAvailable) ?? output, eventName: "SessionStart");
  }

  /// <summary>
  /// Pergunta do harness, ou nulo quando nao cabe perguntar: sessao do Portal ou do Worker, ou
  /// sessao que ja respondeu (uma sessao retomada guarda a resposta).
  /// </summary>
  /// <param name="sessionId">Id da sessao vindo do payload.</param>
  private string? HarnessQuestion(string? sessionId)
  {
    if (harness is null || harness.IsPortalLaunched) return null;
    if (harness.Resolve(sessionId) != Domain.Harness.EHarnessMode.Undecided) return null;

    return TemplateText.Substitute(
      templates.Load(Name, "context-harness"),
      ("SESSION", Domain.Harness.HarnessSessionKey.Of(sessionId)));
  }

  /// <summary>
  /// Bloco {{CONTEXT}}. PURA: recebe o resultado ja lido e devolve o texto — o teste
  /// cobre a formatacao sem precisar de API no ar.
  /// </summary>
  public static string Format(SessionContextResult result)
  {
    if (!result.IsAvailable || result.Context is null)
      return "  " + FailureReason(result.Failure);

    var context = result.Context;
    var text = new StringBuilder();

    text.Append("  Usuario: ").Append(context.DisplayName)
      .Append(" <").Append(context.Email).Append('>').AppendLine();

    text.Append("  Equipes: ")
      .AppendLine(context.Squads.Count > 0
        ? string.Join(", ", context.Squads)
        : "(nenhuma equipe cadastrada)");

    text.AppendLine("  Projetos:");
    if (context.Projects.Count == 0)
      text.AppendLine("    (nenhum projeto vinculado — peca acesso antes de iniciar atividade)");
    else
      foreach (var project in context.Projects)
        text.Append("    - ").Append(project.Name)
          .Append(" [").Append(project.Slug).Append("] — ").Append(project.Role)
          .AppendLine(project.IsActive ? "  <== ATIVO NESTA SESSAO" : string.Empty);

    text.Append("  Projeto ativo: ")
      .AppendLine(context.ActiveProject is { } active
        ? $"{active.Name} [{active.Slug}]"
        : "(nenhum — a sessao nao tem projeto no token; PERGUNTE antes de agir)");

    text.AppendLine("  Subprojetos do projeto ativo:");
    if (context.SubProjects.Count == 0)
      text.AppendLine("    (nenhum subprojeto ativo cadastrado)");
    else
      foreach (var sub in context.SubProjects)
        text.Append("    - ").Append(sub.Name)
          .Append(sub.StackKey is { Length: > 0 } key ? $" (stack: {key})" : string.Empty)
          .Append(sub.IsDefault ? " [padrao]" : string.Empty)
          .Append(sub.IsKnowledgeBaseHub ? " [hub .ai/ e data/]" : string.Empty)
          .Append(" -> ")
          .AppendLine(sub.Path ?? "(caminho nao cadastrado nesta maquina)");

    text.AppendLine("  Workflows disponiveis:");
    if (context.Workflows.Count == 0)
      text.AppendLine("    (nenhum workflow no catalogo deste projeto)");
    else
      foreach (var workflow in context.Workflows)
        text.Append("    - ").Append(workflow.Name).Append(": ").Append(workflow.Title)
          .Append(workflow.IsShared ? " [compartilhado]" : string.Empty)
          .AppendLine(workflow.UseWhen is { Length: > 0 } use ? $"\n      quando usar: {use}" : string.Empty);

    return text.ToString().TrimEnd();
  }

  /// <summary>
  /// Situacao do AGENTS.md local frente ao banco (RIC-280). PURA: recebe o leitor do arquivo
  /// para o teste nao depender de disco. Tres estados, cada um com a acao certa:
  /// em dia (nada a fazer), ausente (materializar) e defasado (materializar, sobrescreve).
  /// Sem projeto ativo ou sem documento no banco o bloco diz isso, em vez de calar.
  /// </summary>
  public static string FormatBootstrapStatus(SessionContext context, Func<string, string?> readLocalFile)
  {
    var text = new StringBuilder();
    text.AppendLine("  Arquivos de bootstrap do projeto ativo (DbToFile; nunca edite na mao):");

    if (context.ActiveProject is null)
    {
      text.Append("    (sem projeto ativo; o AGENTS.md so e conferido com projeto na sessao)");
      return text.ToString();
    }

    var files = context.BootstrapFiles ?? [];
    if (files.Count == 0)
    {
      text.Append("    - AGENTS.md: SEM VERSAO NO BANCO para este projeto. Rode a Sincronizacao do Ambiente ")
        .Append("no Portal (ela renderiza e materializa); ate la, trate o AGENTS.md local como referencia nao confiavel.");
      return text.ToString();
    }

    foreach (var file in files)
    {
      var local = readLocalFile(file.FileName);
      text.Append("    - ").Append(file.FileName).Append(": ");
      if (local is null)
        text.Append("AUSENTE nesta maquina (banco na versao ").Append(file.Version)
          .Append("). Rode a Sincronizacao do Ambiente no Portal antes de seguir; NAO crie o arquivo a mao.");
      else if (string.Equals(CanonicalContent.Hash(local), file.ContentHash, StringComparison.Ordinal))
        text.Append("em dia (versao ").Append(file.Version).Append(')');
      else
        text.Append("DESATUALIZADO (banco na versao ").Append(file.Version)
          .Append("). Rode a Sincronizacao do Ambiente no Portal; o arquivo local sera sobrescrito pelo banco.");
      text.AppendLine();
    }

    return text.ToString().TrimEnd();
  }

  private static string? ReadLocal(IWorkspace workspace, string fileName)
  {
    var path = Path.Combine(workspace.ProjectRoot, fileName.Replace('/', Path.DirectorySeparatorChar));
    return workspace.ReadFile(path);
  }

  /// <summary>Motivo da indisponibilidade + o que corrige. Cada caso aponta uma acao
  /// diferente: token vencido se resolve no Portal, API fora nao.</summary>
  private static string FailureReason(ESessionContextFailure failure) => failure switch
  {
    ESessionContextFailure.MissingToken =>
      "(contexto indisponivel: sem token do harness para este projeto. Entre no Portal com o seu "
      + "usuario, gere o token em Configuracao pessoal > Token do harness e rode a Sincronizacao do "
      + "Ambiente: o token vai cifrado para o perfil local do usuario. "
      + "NAO invente projeto, subprojeto nem workflow: pergunte ao usuario.)",
    ESessionContextFailure.ApiUnreachable =>
      "(contexto indisponivel: a API do orquestrador nao respondeu — verifique se ela esta no ar. "
      + "NAO invente projeto, subprojeto nem workflow: pergunte ao usuario.)",
    ESessionContextFailure.Unauthorized =>
      "(contexto indisponivel: a API recusou o token do harness (401/403) - ele foi revogado ou "
      + "emitido por outra instalacao. Gere outro no Portal (Configuracao pessoal > Token do harness) "
      + "e sincronize o ambiente. "
      + "NAO invente projeto, subprojeto nem workflow: pergunte ao usuario.)",
    ESessionContextFailure.ApiError =>
      "(contexto indisponivel: a API respondeu com erro — consulte o log da API. "
      + "NAO invente projeto, subprojeto nem workflow: pergunte ao usuario.)",
    ESessionContextFailure.InvalidPayload =>
      "(contexto indisponivel: resposta em formato inesperado. "
      + "NAO invente projeto, subprojeto nem workflow: pergunte ao usuario.)",
    _ =>
      "(contexto indisponivel: motivo desconhecido. "
      + "NAO invente projeto, subprojeto nem workflow: pergunte ao usuario.)",
  };
}
