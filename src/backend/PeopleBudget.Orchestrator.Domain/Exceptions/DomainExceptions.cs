namespace PeopleBudget.Orchestrator.Domain.Exceptions;

public class DomainException : Exception
{
  public DomainException(string message) : base(message) { }
}

public class AgentNotFoundException : DomainException
{
  public AgentNotFoundException(string message) : base(message) { }
}

public class WorkflowNotFoundException : DomainException
{
  public WorkflowNotFoundException(string message) : base(message) { }
  public WorkflowNotFoundException(string workflowType, string context)
    : base($"Workflow '{workflowType}/{context}' not found or is inactive.") { }
}

public class DuplicateSkillAssignmentException : DomainException
{
  public DuplicateSkillAssignmentException(string message) : base(message) { }
}

public class InvalidAgentConfigurationException : DomainException
{
  public InvalidAgentConfigurationException(string message) : base(message) { }
}

/// <summary>Tentativa de alterar conteudo do catalogo/template compartilhado
/// (ProjectId == null) sem ser Administrador Global, ou bloco de outro projeto
/// (RIC-97). Mapeada para 403 no GlobalExceptionHandler.</summary>
public class SharedCatalogForbiddenException : DomainException
{
  public SharedCatalogForbiddenException(string message) : base(message) { }
}

public class SkillNotFoundException : DomainException
{
  public SkillNotFoundException(string message) : base(message) { }
}

public class PromptTemplateNotFoundException : DomainException
{
  public PromptTemplateNotFoundException(string message) : base(message) { }
}

public class ToolNotFoundException : DomainException
{
  public ToolNotFoundException(string message) : base(message) { }
}

public class InvalidCredentialsException : DomainException
{
  public InvalidCredentialsException() : base("Invalid credentials.") { }
}

/// <summary>Troca de projeto (switch-area) para um projeto onde o usuario nao tem
/// vinculo ativo/liberado. Nao amplia o escopo: sem membership, sem token.</summary>
public class ProjectAccessDeniedException : DomainException
{
  public Guid ProjectId { get; }
  public ProjectAccessDeniedException(Guid projectId)
    : base("Voce nao tem acesso ao projeto solicitado.")
  {
    ProjectId = projectId;
  }
}

/// <summary>Login externo (Google/SSO) valido, mas a conta foi recem-provisionada
/// (JIT) e ainda esta inativa, aguardando ativacao por um admin.</summary>
public class AccountPendingActivationException : DomainException
{
  public string Email { get; }
  public AccountPendingActivationException(string email)
    : base($"A conta '{email}' foi criada e aguarda ativacao por um administrador.")
  {
    Email = email;
  }
}

public class DuplicateEmailException : DomainException
{
  public DuplicateEmailException(string email) : base($"Email '{email}' is already registered.") { }
}

/// <summary>Token de definicao de senha (primeiro acesso) invalido, ja usado ou
/// expirado.</summary>
public class InvalidPasswordSetupTokenException : DomainException
{
  public InvalidPasswordSetupTokenException()
    : base("Link de definicao de senha invalido ou expirado.") { }
}

public class UserNotFoundException : DomainException
{
  public UserNotFoundException(string id) : base($"User '{id}' not found.") { }
}

public class CannotDeleteLastAdminException : DomainException
{
  public CannotDeleteLastAdminException()
    : base("Cannot delete or deactivate the last active admin user.") { }
}

public class WeakPasswordException : DomainException
{
  public WeakPasswordException(string reason)
    : base($"Password rejected: {reason}") { }
}

public class AccountLockedException : DomainException
{
  public DateTime LockedUntil { get; }
  public AccountLockedException(DateTime lockedUntil)
    : base($"Account is locked until {lockedUntil:o} due to failed login attempts.")
  {
    LockedUntil = lockedUntil;
  }
}

public class RateLimitExceededException : DomainException
{
  public int RetryAfterSeconds { get; }
  public RateLimitExceededException(int retryAfterSeconds)
    : base($"Rate limit exceeded. Retry in {retryAfterSeconds}s.")
  {
    RetryAfterSeconds = retryAfterSeconds;
  }
}

/// <summary>Ja existe uma solicitacao de acesso PENDENTE da mesma pessoa para a
/// mesma area (RIC-78, CA-07).</summary>
public class DuplicateAccessRequestException : DomainException
{
  public DuplicateAccessRequestException()
    : base("Ja existe uma solicitacao de acesso pendente para esta area.") { }
}

/// <summary>A pessoa ja e membro ativo da area — nao precisa solicitar acesso
/// (RIC-78, RN-05).</summary>
public class AlreadyAreaMemberException : DomainException
{
  public AlreadyAreaMemberException()
    : base("Voce ja tem acesso a esta area.") { }
}

/// <summary>Solicitacao de acesso inexistente (approve/reject sobre id invalido).</summary>
public class AccessRequestNotFoundException : DomainException
{
  public AccessRequestNotFoundException(string id) : base($"Access request '{id}' not found.") { }
}

/// <summary>Area (slug) inexistente ou inativa. O controller traduz para um 404
/// generico (anti-enumeracao) — a mensagem nunca chega ao cliente (RIC-78).</summary>
public class AreaNotFoundException : DomainException
{
  public AreaNotFoundException() : base("Area not found.") { }
}

/// <summary>
/// O passo estourou o tempo maximo do backend sem devolver resposta.
///
/// <para>Tem tipo proprio porque muda a decisao de retry: repetir um passo que estourou o
/// relogio, com o mesmo prompt e o mesmo ambiente, custa o timeout inteiro de novo e chega
/// ao mesmo lugar. Em 03/08 foram tres tentativas de 60 minutos — tres horas para uma
/// falha que ja era conhecida na primeira (RIC-227, Frente 7).</para>
/// </summary>
public class StepTimeoutException : DomainException
{
  public StepTimeoutException(string message) : base(message) { }
}

/// <summary>
/// O passo foi encerrado por passar do teto de voltas da invocacao da CLI (RIC-271).
///
/// <para>Mesma decisao de retry do <see cref="StepTimeoutException"/>, pelo mesmo motivo: com o
/// mesmo prompt e o mesmo ambiente, a nova tentativa pagaria as mesmas voltas e chegaria ao
/// mesmo teto. Na DRHORCAMENTO-9532 um unico step deu 103 voltas; tres tentativas seriam mais
/// de 300.</para>
/// </summary>
public class StepTurnLimitException : DomainException
{
  public StepTurnLimitException(string message) : base(message) { }
}

/// <summary>
/// Recurso ja existe com o mesmo valor em um campo unico (slug de projeto, code de
/// atividade).
///
/// <para>Tem tipo proprio porque a resposta certa e 409 com o campo em conflito, nao 500:
/// criar projeto com slug repetido ou atividade com code repetido devolvia
/// <c>InternalError</c> e a unica forma de descobrir o motivo era abrir o banco e ler o
/// E11000 (RIC-254). Conflito de unicidade e resultado previsto de uma entrada do usuario,
/// nao defeito do servidor.</para>
/// </summary>
public class DuplicateResourceException : DomainException
{
  /// <summary>Recurso em conflito (ex.: "projeto", "atividade").</summary>
  public string Resource { get; }

  /// <summary>Campo unico que colidiu (ex.: "slug", "code"), quando identificavel.</summary>
  public string? Field { get; }

  public DuplicateResourceException(string resource, string? field, string message)
    : base(message)
  {
    Resource = resource;
    Field = field;
  }
}

/// <summary>Usuario sem perfil para listar, editar ou executar scripts de banco (403).</summary>
public class DbScriptForbiddenException : DomainException
{
  public DbScriptForbiddenException(string message) : base(message) { }
}
