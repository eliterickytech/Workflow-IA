using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Capabilities;

/// <summary>
/// Perfil de capacidades do PROJETO (RIC-281): <c>project:&lt;slug&gt;</c>, <c>tracker:&lt;provedor&gt;</c>
/// e <c>repository:&lt;provedor&gt;</c> declarados no cadastro do projeto. E contra este perfil que
/// o <c>Requires</c> de uma skill decide se ela cabe no projeto — o mesmo criterio para o sync,
/// para os harnesses e para o prompt do agente.
///
/// <para>Difere do perfil do usuario (<see cref="IUserCapabilityProfileResolver"/>) por nao
/// carregar <c>harness:</c>, que e da pessoa, nao do produto. Falha de resolucao degrada para
/// <see cref="UserCapabilityProfile.Empty"/> (so itens universais), nunca derruba o chamador.</para>
/// </summary>
public interface IProjectCapabilityProfileResolver
{
  Task<UserCapabilityProfile> ResolveAsync(Guid projectId, CancellationToken ct = default);
}
