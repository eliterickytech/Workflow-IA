namespace PeopleBudget.Orchestrator.Domain.Exceptions;

/// <summary>Formato invalido apos um reparo; nao autoriza repetir uma implementacao inteira.</summary>
public sealed class StepContractException(string message) : DomainException(message);
