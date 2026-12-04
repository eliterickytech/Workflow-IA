namespace PeopleBudget.Orchestrator.AgentFramework.Configuration;

public class AgentFrameworkOptions
{
  public const string SectionName = "AgentFramework";

  public OpenAIProviderOptions OpenAI { get; set; } = new();

  public ExecutionRouteOptions ExecutionRoute { get; set; } = new();
}

/// <summary>
/// Politica EXPLICITA de roteamento CLI vs API do runner unificado MAF.
/// A presenca de apiToken NUNCA inverte a rota sozinha: CLI e o default
/// economico (assinaturas flat-rate; API cobra por token). Para preferir
/// API quando houver token, ligar PreferApiWhenTokenPresent.
/// </summary>
public class ExecutionRouteOptions
{
  /// <summary>"auto" (provider do agente decide), "cli" (forca CLI) ou
  /// "api" (forca API).</summary>
  public string Mode { get; set; } = ExecutionRouteModes.Auto;

  /// <summary>Em modo auto: se o agente tem CLI conhecida E ha apiKey
  /// resolvida, prefere a rota API? Default false (economia flat-rate).</summary>
  public bool PreferApiWhenTokenPresent { get; set; }

  /// <summary>
  /// Tool usada quando Mode="cli" e o provider do agente nao mapeia para nenhuma CLI
  /// conhecida. Aceita claude, codex, gemini ou copilot.
  ///
  /// SEM default de proposito. O orquestrador suporta quatro CLIs em pe de igualdade e
  /// nenhuma delas e "a padrao": eleger uma aqui faria o roteador escolher provider por
  /// conta propria, possivelmente um que o usuario nao instalou nem autenticou. Vazio,
  /// o caso cai numa excecao que diz o que configurar.
  /// </summary>
  public string DefaultCliTool { get; set; } = string.Empty;

  /// <summary>Timeout (minutos) de um step executado pela rota CLI. Steps de
  /// CLI rodam agentes completos e passam facil dos 5 minutos do timeout de
  /// API (OpenAI.TimeoutMinutes).</summary>
  public int CliTimeoutMinutes { get; set; } = 60;

  /// <summary>
  /// Ate onde uma conversa de CLI se estende: <c>"execution"</c> (uma conversa para a
  /// execucao inteira) ou <c>"step"</c> (uma por etapa).
  ///
  /// <para>Isto e uma decisao de CUSTO, nao so de continuidade. Medido na execucao
  /// DRHORCAMENTO-9532: com escopo por execucao o contexto nunca reinicia, comeca em 74 mil
  /// tokens por volta na etapa 1, satura em ~294 mil na etapa 3 e fica ali. As 103 voltas do
  /// ExpertDeveloper reenviaram a conversa acumulada das quatro etapas anteriores — 33,7 dos
  /// 54 milhoes de tokens da execucao. O custo nao acompanha o tamanho do prompt (os prompts
  /// que o orquestrador monta somam 0,1% do consumo), acompanha voltas vezes janela
  /// acumulada.</para>
  ///
  /// <para>O default segue <c>"execution"</c> DE PROPOSITO: a economia do escopo por etapa e
  /// esperada, nao medida, e trocar o padrao por expectativa foi o erro que produziu este
  /// diagnostico tarde. Ligar <c>"step"</c> permite medir a mesma issue nos dois escopos e
  /// decidir com numero — a atribuicao de consumo por etapa existe justamente para isso.</para>
  ///
  /// <para>O que se perde com <c>"step"</c>: a etapa deixa de herdar a conversa das
  /// anteriores. O que passa a valer e o que trafega explicitamente — os artefatos SDD
  /// materializados em disco e o prompt montado.</para>
  /// </summary>
  public string CliSessionScope { get; set; } = CliSessionScopes.Execution;
}

/// <summary>Valores aceitos por <see cref="ExecutionRouteOptions.CliSessionScope"/>.</summary>
public static class CliSessionScopes
{
  /// <summary>Uma conversa por execucao: toda etapa herda o contexto das anteriores.</summary>
  public const string Execution = "execution";

  /// <summary>Uma conversa por etapa: o contexto reinicia a cada etapa.</summary>
  public const string Step = "step";

  /// <summary>
  /// Uma conversa por TURNO. So difere de <see cref="Step"/> dentro de uma mesa redonda, onde
  /// varios participantes falam sob a mesma etapa; fora dela, cai no comportamento de etapa.
  ///
  /// <para>Existe porque o corte por etapa deixou a mesa redonda de fora e ela virou o maior
  /// item de consumo. Medido na DRHORCAMENTO-9616: com escopo por etapa, os quatro turnos
  /// compartilhavam uma conversa e a etapa somou 8,6 milhoes de tokens — 47% da execucao,
  /// a unica que SUBIU em relacao ao baseline (+23,7%). O terceiro turno sozinho custou
  /// 4,73 milhoes, mais que a etapa de arquitetura inteira.</para>
  ///
  /// <para>O corte e seguro porque a discussao nao depende da conversa da ferramenta: o
  /// <c>GroupChatStepExecutor</c> monta o log da mesa em <c>BuildDiscussionContext</c> e o
  /// entrega no prompt de cada participante. O que cada um precisa saber do que foi dito ja
  /// viaja explicitamente.</para>
  /// </summary>
  public const string Turn = "turn";
}

public static class ExecutionRouteModes
{
  public const string Auto = "auto";
  public const string Cli = "cli";
  public const string Api = "api";
}

public class OpenAIProviderOptions
{
  public string Endpoint { get; set; } = "https://api.openai.com/v1/";
  public string Model { get; set; } = "gpt-4o-mini";
  public string DefaultAgentName { get; set; } = "PeopleBudget-Orchestrator";
  public int TimeoutMinutes { get; set; } = 5;
  public int MaxOutputTokensCap { get; set; } = 16384;
  /// <summary>Temperatura default usada pelos backends de API direta (MAF/OpenAI)
  /// desde que temperatura deixou de ser por-agente (M106).</summary>
  public double DefaultTemperature { get; set; } = 0.3;
}
