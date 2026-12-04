using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.User;


/// <summary>Elemento de `projects[].roleIds[]`: `_id` (CSUUID) + FK `roleId` -> roles._id.</summary>
public class MembershipRoleRef
{
  public Guid Id { get; private set; }
  public RoleId RoleId { get; private set; } = default!;

  private MembershipRoleRef() { }

  public static MembershipRoleRef Create(RoleId roleId)
    => new() { Id = Guid.NewGuid(), RoleId = roleId };
}

/// <summary>Elemento de `projects[].squadIds[]`: `_id` (CSUUID) + FK `squadId` -> squads._id.</summary>
public class MembershipSquadRef
{
  public Guid Id { get; private set; }
  public SquadId SquadId { get; private set; } = default!;

  private MembershipSquadRef() { }

  public static MembershipSquadRef Create(SquadId squadId)
    => new() { Id = Guid.NewGuid(), SquadId = squadId };
}

/// <summary>Elemento de `projects[].llmProviders[]` (por projeto): `_id` (CSUUID)
/// + FK `llmProviderId` -> llm_providers._id (CSUUID) + a chave de API do usuario
/// para este provider, JA CIFRADA (`apiToken`, DataProtection — mesmo esquema dos
/// PATs). A chave voltou a ser do usuario (era do provider, em plaintext) — ver
/// M092/M093.</summary>
public class UserLlmProviderRef
{
  public Guid Id { get; private set; }
  public AiProviderId LlmProviderId { get; private set; } = default!;

  /// <summary>Chave de API cifrada (DataProtection). Null enquanto nao configurada.</summary>
  public string? ApiTokenEncrypted { get; private set; }

  /// <summary>Snapshot de prontidao da CLI deste provider no host/OS-user, gravado
  /// aqui para a tela de Provedores LLM CARREGAR do banco em vez de sondar a cada
  /// abertura. O probe so roda quando o snapshot esta vazio (<see cref="UpdatedAt"/>
  /// null = 1a vez) ou quando o usuario re-testa/reautentica no slider. Vive por
  /// provider, junto do token, e nao no perfil compartilhado — e por maquina.</summary>
  public bool? Installed { get; private set; }

  /// <summary>Tri-state (igual ao probe): true = verificado autenticado; false =
  /// verificado NAO autenticado; null = nao verificavel.</summary>
  public bool? Authenticated { get; private set; }

  /// <summary>
  /// Caminho absoluto do executavel da CLI deste provider nesta maquina. E a FONTE UNICA
  /// de verdade para invocar a LLM: launcher, probe e smoke test resolvem por aqui antes de
  /// qualquer varredura de PATH.
  ///
  /// <para>E um dado de ENTRADA — o usuario informa em Configuracao pessoal &gt; Ambiente. O
  /// probe so o preenche quando esta vazio (conveniencia de primeira vez) e nunca o
  /// sobrescreve: antes o snapshot do probe reescrevia este campo a cada carga da tela, o que
  /// desfazia qualquer caminho escolhido pelo usuario.</para>
  /// </summary>
  public string? ResolvedPath { get; private set; }

  /// <summary>Razao acionavel do ultimo probe (ex.: "nao encontrada no PATH").</summary>
  public string? Detail { get; private set; }

  /// <summary>Quando o snapshot de prontidao foi gravado (UTC). Null = nunca
  /// sondado — dispara o probe de 1a vez.</summary>
  public DateTime? UpdatedAt { get; private set; }

  private UserLlmProviderRef() { }

  public static UserLlmProviderRef Create(AiProviderId llmProviderId, string? apiTokenEncrypted = null)
    => new() { Id = Guid.NewGuid(), LlmProviderId = llmProviderId, ApiTokenEncrypted = apiTokenEncrypted };

  /// <summary>True quando ja ha um snapshot de prontidao gravado (nao precisa sondar).</summary>
  public bool HasReadiness => UpdatedAt.HasValue;

  /// <summary>True quando ha uma chave de API cadastrada (apiToken cifrado) para este
  /// provider. Nao valida o formato/conteudo — so a presenca; a decifragem/uso fica no
  /// resolver de execucao.</summary>
  public bool HasApiToken => !string.IsNullOrEmpty(ApiTokenEncrypted);

  /// <summary>Escolha da pessoa para geracao: api ou cli. Nulo preserva o comportamento legado.</summary>
  public string? PreferredChannel { get; private set; }

  public void SetPreferredChannel(string channel)
  {
    var normalized = channel.Trim().ToLowerInvariant();
    if (normalized is not ("api" or "cli"))
      throw new ArgumentException("Selecione API key ou CLI.", nameof(channel));
    PreferredChannel = normalized;
  }

  /// <summary>True quando a CLI deste provider esta pronta no host segundo o ultimo
  /// snapshot do probe: instalada e verificada como autenticada.</summary>
  public bool CliReady => Installed == true && Authenticated == true;

  /// <summary>Canal de execucao deste provider para o usuario, a partir do snapshot no
  /// vinculo. Delega a <see cref="LlmChannelPolicy"/> (regra unica compartilhada): chave
  /// de API tem precedencia sobre a CLI; sem chave, usa a CLI quando instalada e
  /// autenticada; senao <see cref="ELlmChannel.None"/>.</summary>
  public ELlmChannel ResolveChannel()
    => PreferredChannel switch
    {
      "api" => HasApiToken ? ELlmChannel.ApiKey : ELlmChannel.None,
      "cli" => CliReady ? ELlmChannel.Cli : ELlmChannel.None,
      _ => LlmChannelPolicy.Resolve(HasApiToken, Installed == true, Authenticated),
    };

  /// <summary>Atualiza (ou define) a chave de API cifrada SEM tocar no snapshot de
  /// prontidao — salvar token nao pode apagar o resultado do probe, e vice-versa.</summary>
  public void SetApiToken(string? apiTokenEncrypted) => ApiTokenEncrypted = apiTokenEncrypted;

  /// <summary>Define o caminho do executavel desta CLI. String vazia limpa o cadastro.
  /// Nao toca no snapshot de prontidao nem no token.</summary>
  public void SetResolvedPath(string? resolvedPath)
    => ResolvedPath = string.IsNullOrWhiteSpace(resolvedPath) ? null : resolvedPath.Trim();

  /// <summary>Grava o snapshot de prontidao da CLI (resultado do probe) e carimba
  /// <see cref="UpdatedAt"/>. Nao toca no token nem em <see cref="ResolvedPath"/>.</summary>
  public void SetReadiness(bool installed, bool? authenticated, string? detail)
  {
    Installed = installed;
    Authenticated = authenticated;
    Detail = detail;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>True quando a autenticacao ja foi VERIFICADA como boa alguma vez — o unico
  /// estado que uma sondagem sem veredito nao pode desfazer.</summary>
  public bool AuthenticationVerified => Authenticated == true;

  /// <summary>True quando a verificacao positiva ainda esta dentro da validade
  /// <paramref name="ttl"/>. Fora dela vale re-testar, dentro dela nao — e o que evita
  /// gastar uma chamada real de LLM a cada carga de tela nas CLIs sem subcomando de status.</summary>
  public bool AuthenticationVerifiedWithin(TimeSpan ttl)
    => AuthenticationVerified && UpdatedAt is DateTime stamp && DateTime.UtcNow - stamp < ttl;

  /// <summary>
  /// Grava o snapshot SO quando a sondagem produziu VEREDITO. "Nao verificavel"
  /// (<paramref name="authenticated"/> null) sobre um <see cref="Authenticated"/> ja
  /// verificado nao grava nada e devolve false.
  ///
  /// <para>Desconhecido nao e o mesmo que "caiu": era <see cref="SetReadiness"/> direto que
  /// deixava um probe inconclusivo (copilot guarda o token no credential store, fora do
  /// alcance) apagar um true recem-verificado — e a tela passava a dizer que a conexao
  /// tinha caido logo depois de um teste bem-sucedido.</para>
  /// </summary>
  public bool TrySetReadiness(bool installed, bool? authenticated, string? detail)
  {
    if (authenticated is null && AuthenticationVerified) return false;

    SetReadiness(installed, authenticated, detail);
    return true;
  }

  /// <summary>Preenche <see cref="ResolvedPath"/> APENAS quando ainda esta vazio — usado pelo
  /// probe para semear o caminho na primeira deteccao sem jamais sobrescrever a escolha do
  /// usuario. True quando gravou.</summary>
  public bool SeedResolvedPathIfMissing(string? resolvedPath)
  {
    if (!string.IsNullOrWhiteSpace(ResolvedPath) || string.IsNullOrWhiteSpace(resolvedPath))
      return false;

    ResolvedPath = resolvedPath.Trim();
    return true;
  }
}

/// <summary>Elemento de `projects[].mcpServers[]` (por projeto): `_id` (CSUUID)
/// + FK `mcpServerId` -> mcp_servers._id + a credencial PESSOAL do usuario para o
/// server, JA CIFRADA (`apiToken`, DataProtection — mesmo esquema dos PATs/LLM).
/// Na invocacao a credencial do usuario tem precedencia sobre a ApiKey
/// compartilhada do servidor (RIC-62/D2).</summary>
public class UserMcpServerRef
{
  public Guid Id { get; private set; }
  public McpServerId McpServerId { get; private set; } = default!;

  /// <summary>Credencial cifrada (DataProtection). Null enquanto nao configurada.</summary>
  public string? ApiTokenEncrypted { get; private set; }

  /// <summary>Ultimos 4 caracteres do token, para exibicao mascarada.</summary>
  public string? TokenLast4 { get; private set; }

  /// <summary>Validade do token informada pelo usuario (data). Nula = sem validade conhecida.</summary>
  public DateTime? ExpiresAt { get; private set; }

  private UserMcpServerRef() { }

  public static UserMcpServerRef Create(
    McpServerId mcpServerId,
    string? apiTokenEncrypted = null,
    string? tokenLast4 = null,
    DateTime? expiresAt = null)
    => new()
    {
      Id = Guid.NewGuid(),
      McpServerId = mcpServerId,
      ApiTokenEncrypted = apiTokenEncrypted,
      TokenLast4 = tokenLast4,
      ExpiresAt = expiresAt?.Date
    };

  /// <summary>Muda so a validade, mantendo o token.</summary>
  public void SetExpiresAt(DateTime? expiresAt) => ExpiresAt = expiresAt?.Date;

  /// <summary>Token vencido na data informada.</summary>
  public bool IsExpired(DateTime today) => ExpiresAt is { } at && at.Date < today.Date;
}

/// <summary>Elemento de `projects[].subProjectPaths[]`: mapeia o caminho LOCAL de
/// um subprojeto na maquina do usuario. `_id` (CSUUID) proprio + FK `subProjectId`
/// -> projects.subProjects[]._id. O nome de exibicao NAO fica aqui — vem do
/// `displayName` do subprojeto (fonte de verdade). `SubProjectId` e nullable so
/// para tolerar itens legados nao-casados na migracao (o `path` e preservado).</summary>
public class SubProjectPath
{
  public Guid Id { get; private set; }
  public SubProjectId? SubProjectId { get; private set; }
  public string Path { get; private set; } = default!;
  public bool IsActive { get; private set; }

  /// <summary>
  /// Este e o repositorio CENTRALIZADOR de IA — onde `.ai/` e `data/` moram de verdade
  /// (RIC-235). No maximo um por vinculo.
  ///
  /// <para>Existe porque o agente precisava adivinhar. Em 10/08/2026 o ProductOwner leu no
  /// `AGENTS.md` do `hr-peoplebudget-management` que `.ai/` e `data/` seriam juncoes para o hub,
  /// nao encontrou nenhuma das duas (o modelo de juncoes foi substituido pela materializacao sob
  /// demanda na RIC-148), saiu procurando um repositorio que as tivesse e parou no
  /// `hr-peoplebudget-instructions` — onde escreveu artefatos e REMOVEU arquivos, fora de
  /// qualquer escopo da execucao.</para>
  ///
  /// <para>Com a marcacao explicita, o hub deixa de ser deduzido pela presenca acidental de
  /// pastas e passa a ser declarado por quem configurou a maquina.</para>
  /// </summary>
  public bool IsDefaultForAI { get; private set; }

  public DateTime CreatedAt { get; private set; }
  public DateTime UpdatedAt { get; private set; }

  private SubProjectPath() { }

  public static SubProjectPath Create(
    SubProjectId? subProjectId, string path, bool isActive = true, bool isDefaultForAI = false)
    => new()
    {
      Id = Guid.NewGuid(),
      SubProjectId = subProjectId,
      Path = path.Trim(),
      IsActive = isActive,
      IsDefaultForAI = isDefaultForAI,
      CreatedAt = DateTime.UtcNow,
      UpdatedAt = DateTime.UtcNow
    };

  /// <summary>Liga ou desliga a marca de centralizador. Quem garante a exclusividade e o
  /// vinculo (<c>UserProjectMembership.SetSubProjectPaths</c>), nao este objeto: um caminho
  /// sozinho nao tem como saber dos outros.</summary>
  public void SetDefaultForAI(bool isDefault)
  {
    IsDefaultForAI = isDefault;
    UpdatedAt = DateTime.UtcNow;
  }
}
