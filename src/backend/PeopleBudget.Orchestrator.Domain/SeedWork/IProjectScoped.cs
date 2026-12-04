namespace PeopleBudget.Orchestrator.Domain.SeedWork;

/// <summary>
/// Marca um aggregate como escopavel por projeto (RIC-87). <see cref="ProjectId"/>
/// null = catalogo COMPARTILHADO (building block visivel a todos os projetos; o MAF
/// compoe em qualquer projeto). Com valor = exclusivo daquele projeto.
///
/// Centraliza o escopo: qualquer listagem de itens <see cref="IProjectScoped"/> pode
/// aplicar o filtro por projeto via a extensao unica <c>ApplyScope</c>, sem reescrever
/// a regra em cada handler. No MongoDB o campo e "gratis" (schemaless — documento sem
/// o campo le como null = compartilhado), entao adicionar o escopo a uma colecao nova
/// nao exige migracao de dado, apenas a propriedade + o filtro central.
/// </summary>
public interface IProjectScoped
{
  Guid? ProjectId { get; }
}
