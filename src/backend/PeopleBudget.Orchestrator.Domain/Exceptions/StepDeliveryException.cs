namespace PeopleBudget.Orchestrator.Domain.Exceptions;

/// <summary>Entrega nao comprovada; retomar exige corrigir o impedimento, sem repetir a CLI automaticamente.</summary>
public sealed class StepDeliveryException(string message) : DomainException(message);
