using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Capabilities;

/// <summary>Resolve o perfil de capacidades do usuario em um projeto (RIC-201) a
/// partir do BANCO: tracker e repositorio configurados em Configuracao pessoal,
/// projeto ativo e harnesses de CLI liberados. Usado pelo sincronizador e, na
/// RIC-202, pelo runtime — sempre uma unica resolucao por execucao.
///
/// Falha de resolucao NAO deve derrubar o chamador: a implementacao degrada para
/// <see cref="UserCapabilityProfile.Empty"/> (apenas itens universais).</summary>
public interface IUserCapabilityProfileResolver
{
  Task<UserCapabilityProfile> ResolveAsync(Guid userId, Guid projectId, CancellationToken ct = default);
}
