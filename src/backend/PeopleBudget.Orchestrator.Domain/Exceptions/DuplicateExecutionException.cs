namespace PeopleBudget.Orchestrator.Domain.Exceptions;

public sealed class DuplicateExecutionException() : Exception("Identificador de execucao ja registrado.");
