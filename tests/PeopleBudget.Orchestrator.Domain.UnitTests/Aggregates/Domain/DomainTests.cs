using PeopleBudget.Orchestrator.Domain.ValueObjects;

// Alias totalmente qualificado: o tipo do aggregate se chama "Domain" e colide
// com o nome do assembly/namespace PeopleBudget.Orchestrator.Domain.
using DomainAggregate = global::PeopleBudget.Orchestrator.Domain.Aggregates.Domain.Domain;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Domain;

public class DomainTests
{
  private static DomainAggregate NewDomain()
    => DomainAggregate.Create(ProjectId.CreateNew(), Guid.NewGuid());

  [Fact]
  public void Create_SetsDefaults()
  {
    var projectId = ProjectId.CreateNew();
    var createdBy = Guid.NewGuid();

    var sut = DomainAggregate.Create(projectId, createdBy);

    Assert.Equal(projectId, sut.ProjectId);
    Assert.Equal(createdBy, sut.CreatedBy);
    Assert.True(sut.IsActive);
    Assert.NotEqual(default, sut.CreatedAt);
    Assert.NotEqual(Guid.Empty, sut.Id.Value);
    Assert.Empty(sut.Urls);
    Assert.Null(sut.UpdatedAt);
    Assert.Null(sut.UpdatedBy);
    Assert.Empty(sut.DomainEvents);
  }

  [Fact]
  public void Create_WithNullProjectId_Throws()
    => Assert.Throws<ArgumentNullException>(() => DomainAggregate.Create(null!, Guid.NewGuid()));

  [Fact]
  public void Create_WithEmptyCreatedBy_Throws()
    => Assert.Throws<ArgumentException>(() => DomainAggregate.Create(ProjectId.CreateNew(), Guid.Empty));

  [Fact]
  public void AddUrl_AddsNormalizedUrlAndTouchesUpdatedAt()
  {
    var sut = NewDomain();

    var url = sut.AddUrl("  HTTP://Example.COM/  ");

    Assert.Single(sut.Urls);
    Assert.Equal("http://example.com", url.Url);
    Assert.True(url.IsActive);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void AddUrl_Idempotent_ReactivatesExistingInsteadOfDuplicating()
  {
    var sut = NewDomain();
    var first = sut.AddUrl("http://a.com");
    sut.DeactivateUrl(first.Id);

    var second = sut.AddUrl("HTTP://A.COM/");

    Assert.Single(sut.Urls);
    Assert.Equal(first.Id, second.Id);
    Assert.True(second.IsActive);
  }

  [Fact]
  public void DeactivateUrl_ThenActivateUrl_TogglesFlag()
  {
    var sut = NewDomain();
    var url = sut.AddUrl("http://a.com");

    sut.DeactivateUrl(url.Id);
    Assert.False(sut.Urls.Single().IsActive);

    sut.ActivateUrl(url.Id);
    Assert.True(sut.Urls.Single().IsActive);
  }

  [Fact]
  public void ActivateUrl_WithUnknownId_Throws()
  {
    var sut = NewDomain();

    Assert.Throws<InvalidOperationException>(() => sut.ActivateUrl(DomainUrlId.CreateNew()));
  }

  [Fact]
  public void DeactivateUrl_WithUnknownId_Throws()
  {
    var sut = NewDomain();

    Assert.Throws<InvalidOperationException>(() => sut.DeactivateUrl(DomainUrlId.CreateNew()));
  }

  [Fact]
  public void RemoveUrl_RemovesExisting()
  {
    var sut = NewDomain();
    var url = sut.AddUrl("http://a.com");

    sut.RemoveUrl(url.Id);

    Assert.Empty(sut.Urls);
  }

  [Fact]
  public void RemoveUrl_WithUnknownId_Throws()
  {
    var sut = NewDomain();

    Assert.Throws<InvalidOperationException>(() => sut.RemoveUrl(DomainUrlId.CreateNew()));
  }

  [Fact]
  public void Deactivate_SetsInactiveAndUpdatedMetadata()
  {
    var sut = NewDomain();
    var updatedBy = Guid.NewGuid();

    sut.Deactivate(updatedBy);

    Assert.False(sut.IsActive);
    Assert.Equal(updatedBy, sut.UpdatedBy);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void Activate_SetsActiveAndUpdatedMetadata()
  {
    var sut = NewDomain();
    sut.Deactivate(Guid.NewGuid());
    var updatedBy = Guid.NewGuid();

    sut.Activate(updatedBy);

    Assert.True(sut.IsActive);
    Assert.Equal(updatedBy, sut.UpdatedBy);
  }
}
