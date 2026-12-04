using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.User;

/// <summary>
/// Vinculo de uma pessoa (User) a um projeto/empresa (tenant). Carrega a
/// IDENTIDADE e o PERFIL daquele projeto: a mesma pessoa pode ter email/senha
/// diferentes por empresa, e em cada projeto ter varias funcoes e squads.
/// `Email` e a chave de login (unico no sistema).
/// </summary>
public class UserProjectMembership
{
  /// <summary>_id proprio do vinculo (CSUUID). Convencao: todo elemento de array
  /// em `users` carrega o seu proprio `_id`.</summary>
  public Guid Id { get; private set; }
  public ProjectId ProjectId { get; private set; } = default!;
  public string Email { get; private set; } = default!;
  public string? PasswordHash { get; private set; }
  public string? GoogleId { get; private set; }
  public string DisplayName { get; private set; } = default!;
  public bool IsActive { get; private set; }

  /// <summary>Gate de liberacao pelo Admin: o vinculo nasce pendente
  /// (IsPendingRelease=true) e so pode ser usado (login/consumo) apos o Admin
  /// liberar (<see cref="Release"/> -> false), o que dispara o e-mail de "Definir
  /// senha". Distinto de <see cref="IsActive"/> (porteiro on/off).</summary>
  public bool IsPendingRelease { get; private set; }

  /// <summary>Credencial perpetua deste usuario NESTE projeto (RIC-267), cifrada com o mesmo
  /// <c>ISecretProtector</c> usado nos PATs. E o valor que a materializacao escreve em
  /// perfil local, de onde os hooks e o MCP
  /// leem — eles rodam fora de qualquer sessao e nao tinham de onde tirar autenticacao.
  ///
  /// <para>Nao e a senha, e nao serve para entrar no Portal: e um token de API, revogavel,
  /// regravado a cada login e a cada troca de senha. Guardar a SENHA aqui daria a quem lesse o
  /// arquivo o acesso que a pessoa tem em todo lugar onde aquela senha sirva.</para></summary>
  public string? ApiTokenProtected { get; private set; }

  /// <summary>Quando o token do harness foi emitido pela ultima vez (RIC-277). So informa a tela;
  /// nao entra na validacao. Nulo sem token ou em vinculo anterior a este campo.</summary>
  public DateTime? ApiTokenIssuedAt { get; private set; }

  /// <summary>SHA-256 (hex) do token do harness em vigor (RIC-277). E o que torna a revogacao real: o
  /// token nao expira, entao a API so o aceita enquanto o hash bater com o daqui. Revogar ou
  /// gerar outro troca o hash, e o token antigo passa a ser recusado mesmo copiado para outro lugar.
  /// Nulo em vinculo anterior a este campo.</summary>
  public string? ApiTokenHash { get; private set; }

  /// <summary>Hash (SHA-256) do token de definicao de senha enviado por e-mail
  /// na ativacao. O token cru so existe no link do e-mail. Null quando nao ha
  /// fluxo pendente.</summary>
  public string? PasswordSetupTokenHash { get; private set; }
  public DateTime? PasswordSetupTokenExpiresAt { get; private set; }

  private List<MembershipRoleRef> _roleRefs = new();
  public IReadOnlyCollection<RoleId> RoleIds => _roleRefs.Select(r => r.RoleId).ToList().AsReadOnly();

  private List<MembershipSquadRef> _squadRefs = new();
  public IReadOnlyCollection<SquadId> SquadIds => _squadRefs.Select(r => r.SquadId).ToList().AsReadOnly();

  /// <summary>Caminhos LOCAIS dos subprojetos neste vinculo (por projeto). Cada
  /// elemento tem seu `_id` (CSUUID) + FK `subProjectId`. Fica FORA de Settings
  /// (que so guarda tracker/repositorio).</summary>
  private List<SubProjectPath> _subProjectPaths = new();
  public IReadOnlyCollection<SubProjectPath> SubProjectPaths => _subProjectPaths.AsReadOnly();

  /// <summary>Provedores LLM deste vinculo (por projeto): cada elemento tem `_id`
  /// (CSUUID), FK `llmProviderId` e a chave de API do usuario CIFRADA (`apiToken`).
  /// A chave voltou a ser do usuario (era do provider, em plaintext).</summary>
  private List<UserLlmProviderRef> _llmProviders = new();
  public IReadOnlyCollection<UserLlmProviderRef> LlmProviders => _llmProviders.AsReadOnly();

  /// <summary>Credenciais MCP deste vinculo (por projeto): cada elemento tem `_id`
  /// (CSUUID), FK `mcpServerId` e a credencial do usuario CIFRADA (`apiToken`).
  /// Espelha o padrao de `llmProviders[]` (RIC-62/D2).</summary>
  private List<UserMcpServerRef> _mcpServers = new();
  public IReadOnlyCollection<UserMcpServerRef> McpServers => _mcpServers.AsReadOnly();

  /// <summary>Configuracao pessoal do usuario neste vinculo (wizard de onboarding
  /// RIC-17): caminhos de subprojetos + credenciais de tracker/repositorio (PATs
  /// criptografados). Null enquanto o onboarding nao foi feito.</summary>
  public MembershipSettings? Settings { get; private set; }

  public DateTime CreatedAt { get; private set; }
  public DateTime? LastLoginAt { get; private set; }

  private UserProjectMembership() { }

  public static UserProjectMembership Create(
    ProjectId projectId,
    string email,
    string? passwordHash,
    string? googleId,
    string displayName,
    IEnumerable<RoleId>? roleIds = null,
    IEnumerable<SquadId>? squadIds = null,
    bool isPendingRelease = false)
    => new()
    {
      Id = Guid.NewGuid(),
      ProjectId = projectId,
      Email = NormalizeEmail(email),
      PasswordHash = passwordHash,
      GoogleId = googleId,
      DisplayName = displayName.Trim(),
      _roleRefs = DedupeRoles(roleIds),
      _squadRefs = DedupeSquads(squadIds),
      IsActive = true,
      IsPendingRelease = isPendingRelease,
      CreatedAt = DateTime.UtcNow
    };

  public void UpdateProfile(string? displayName)
  {
    if (!string.IsNullOrWhiteSpace(displayName)) DisplayName = displayName.Trim();
  }

  public void SetRoles(IEnumerable<RoleId> roleIds) => _roleRefs = DedupeRoles(roleIds);
  public void SetSquads(IEnumerable<SquadId> squadIds) => _squadRefs = DedupeSquads(squadIds);
  public bool HasRole(RoleId roleId) => _roleRefs.Any(r => r.RoleId == roleId);

  /// <summary>Substitui a configuracao pessoal (settings) do vinculo. Os PATs ja
  /// chegam criptografados (a camada de aplicacao cuida da cifra).</summary>
  public void UpdateSettings(MembershipSettings settings) => Settings = settings;

  /// <summary>Substitui a lista de caminhos de subprojetos deste vinculo.</summary>
  /// <summary>
  /// Substitui os caminhos locais dos subprojetos, garantindo que <b>no maximo um</b> esteja
  /// marcado como centralizador de IA (RIC-235).
  ///
  /// <para>Vencendo o ULTIMO marcado, nao o primeiro: quando o operador liga o toggle de um
  /// subprojeto na tela, a intencao dele e que aquele passe a valer — desligar o novo e manter o
  /// antigo faria o clique nao surtir efeito.</para>
  ///
  /// <para>A exclusividade mora aqui e nao em <see cref="SubProjectPath"/> porque um caminho
  /// sozinho nao enxerga os outros. Sem isso, dois centralizadores marcados deixariam o agente
  /// de novo na situacao de escolher — que e exatamente o que a marca existe para eliminar.</para>
  /// </summary>
  public void SetSubProjectPaths(IEnumerable<SubProjectPath> paths)
  {
    var list = (paths ?? Enumerable.Empty<SubProjectPath>()).ToList();

    var winner = list.LastOrDefault(path => path.IsDefaultForAI);

    foreach (var path in list.Where(path => path.IsDefaultForAI && !ReferenceEquals(path, winner)))
      path.SetDefaultForAI(false);

    _subProjectPaths = list;
  }

  /// <summary>Caminho local do repositorio centralizador de IA, quando marcado. Null significa
  /// que ninguem foi marcado — e o chamador precisa tratar isso, nao adivinhar.</summary>
  public string? DefaultAIPath
    => _subProjectPaths.FirstOrDefault(path => path.IsDefaultForAI && path.IsActive)?.Path;

  /// <summary>Substitui a lista de provedores LLM (com apiToken cifrado) do vinculo.</summary>
  /// <summary>Substitui a lista de LLMs do vinculo, deduplicando por LlmProviderId
  /// (mantendo o ref com token cifrado quando houver): o storage nunca retem refs
  /// duplicados do mesmo provider.</summary>
  public void SetLlmProviders(IEnumerable<UserLlmProviderRef> providers)
    => _llmProviders = (providers ?? Enumerable.Empty<UserLlmProviderRef>())
      .GroupBy(r => r.LlmProviderId.Value)
      .Select(g => g.FirstOrDefault(r => !string.IsNullOrEmpty(r.ApiTokenEncrypted)) ?? g.First())
      .ToList();

  /// <summary>Substitui a lista de credenciais MCP (com apiToken cifrado) do vinculo.</summary>
  public void SetMcpServers(IEnumerable<UserMcpServerRef> servers)
    => _mcpServers = (servers ?? Enumerable.Empty<UserMcpServerRef>()).ToList();

  public void LinkGoogle(string googleId) => GoogleId = googleId;
  public void RecordLogin() => LastLoginAt = DateTime.UtcNow;
  public void Activate() => IsActive = true;
  public void Deactivate() => IsActive = false;

  /// <summary>Inicia o fluxo de definicao de senha (chamado na ativacao de um
  /// first-access). Guarda o HASH do token e a expiracao.</summary>
  public void StartPasswordSetup(string tokenHash, DateTime expiresAtUtc)
  {
    PasswordSetupTokenHash = tokenHash;
    PasswordSetupTokenExpiresAt = expiresAtUtc;
  }

  /// <summary>Libera o vinculo pelo admin: sai do estado pendente
  /// (IsPendingRelease=false) e inicia o fluxo de definicao de senha (guarda o
  /// token enviado por e-mail). A senha so e gravada quando a pessoa conclui o
  /// fluxo "Definir senha". Nao mexe em <see cref="IsActive"/> — o porteiro de
  /// login e controlado separadamente.</summary>
  public void Release(string tokenHash, DateTime expiresAtUtc)
  {
    IsPendingRelease = false;
    PasswordSetupTokenHash = tokenHash;
    PasswordSetupTokenExpiresAt = expiresAtUtc;
  }

  /// <summary>Token valido = casa o hash, existe e nao expirou.</summary>
  public bool IsPasswordSetupTokenValid(string tokenHash, DateTime nowUtc)
    => !string.IsNullOrEmpty(PasswordSetupTokenHash)
       && PasswordSetupTokenHash == tokenHash
       && PasswordSetupTokenExpiresAt.HasValue
       && PasswordSetupTokenExpiresAt.Value > nowUtc;

  /// <summary>Conclui a definicao de senha: grava a senha, limpa o token e marca
  /// a conta como ativa e liberada (nao mais pendente).</summary>
  public void CompletePasswordSetup(string passwordHash)
  {
    SetPasswordHash(passwordHash);
    PasswordSetupTokenHash = null;
    PasswordSetupTokenExpiresAt = null;
    IsPendingRelease = false;
    IsActive = true;
  }

  public void SetPasswordHash(string newHash)
  {
    if (string.IsNullOrWhiteSpace(newHash))
      throw new ArgumentException("Password hash cannot be empty.", nameof(newHash));
    PasswordHash = newHash;
  }

  /// <summary>
  /// Grava a credencial perpetua ja cifrada (RIC-267). Vazio limpa, que e como se revoga.
  ///
  /// <para>Duas pontas chamam isto. O LOGIN regrava a credencial a cada entrada, o que mantem o
  /// perfil local mesmo depois de uma revogacao. A TROCA DE SENHA limpa: quem troca a
  /// senha costuma fazer isso porque a antiga vazou, e deixar valendo um token emitido sob ela
  /// manteria aberta justamente a porta que a troca deveria fechar — o proximo login grava outra.</para>
  /// </summary>
  /// <param name="protectedToken">Token cifrado; vazio revoga.</param>
  /// <param name="tokenHash">SHA-256 do token em claro, usado para recusar token revogado.</param>
  public void SetApiToken(string? protectedToken, string? tokenHash = null)
  {
    ApiTokenProtected = string.IsNullOrWhiteSpace(protectedToken) ? null : protectedToken;
    ApiTokenIssuedAt = ApiTokenProtected is null ? null : DateTime.UtcNow;
    ApiTokenHash = ApiTokenProtected is null ? null : tokenHash;
  }

  /// <summary>
  /// O token do harness apresentado ainda e o deste vinculo? Sem token no vinculo, nao. Sem hash
  /// gravado (vinculo anterior a RIC-277), aceita enquanto houver token, para nao derrubar quem ja
  /// tinha; o proximo login ou geracao grava o hash.
  /// </summary>
  /// <param name="tokenHash">SHA-256 (hex) do token apresentado.</param>
  public bool AcceptsHarnessToken(string tokenHash)
    => ApiTokenProtected is not null
       && (ApiTokenHash is null || string.Equals(ApiTokenHash, tokenHash, StringComparison.OrdinalIgnoreCase));

  private static string NormalizeEmail(string value) => value.Trim().ToLowerInvariant();

  private static List<MembershipRoleRef> DedupeRoles(IEnumerable<RoleId>? values)
    => values is null ? new() : values.Distinct().Select(MembershipRoleRef.Create).ToList();

  private static List<MembershipSquadRef> DedupeSquads(IEnumerable<SquadId>? values)
    => values is null ? new() : values.Distinct().Select(MembershipSquadRef.Create).ToList();
}
