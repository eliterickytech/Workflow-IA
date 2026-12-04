using MediatR;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Application.Interfaces.Events;

namespace PeopleBudget.Orchestrator.Application.Models.Events;

/// <summary>
/// Envelope que leva um <see cref="IDomainEvent"/> ao MediatR.
///
/// <para>Existe para manter o Domain puro: <c>IDomainEvent</c> NAO herda de
/// <c>INotification</c>, senao o projeto Domain — hoje sem nenhum
/// <c>PackageReference</c> — passaria a depender do MediatR. O acoplamento com o
/// mediador fica aqui, na Application, onde ele ja e uma dependencia legitima.</para>
///
/// <para>Handler de evento se escreve como
/// <c>INotificationHandler&lt;DomainEventNotification&lt;WorkflowStartedEvent&gt;&gt;</c>.</para>
/// </summary>
public sealed record DomainEventNotification<TEvent>(TEvent DomainEvent) : INotification
  where TEvent : IDomainEvent;
