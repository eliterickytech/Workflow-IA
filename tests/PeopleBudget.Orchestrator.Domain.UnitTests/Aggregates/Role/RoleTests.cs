using RoleAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Role.Role;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Role;

public class RoleTests
{
  [Fact]
  public void Create_SetsDefaultsAndTrims()
  {
    var by = Guid.NewGuid();

    var sut = RoleAggregate.Create("  Administrador  ", "  admin geral  ", "  #fff  ", "  shield  ", by);

    Assert.Equal("Administrador", sut.Name);
    Assert.Equal("admin geral", sut.Description);
    Assert.Equal("#fff", sut.Color);
    Assert.Equal("shield", sut.Icon);
    Assert.True(sut.IsActive);
    Assert.Equal(by, sut.CreatedBy);
    Assert.NotEqual(default(DateTime), sut.CreatedAt);
    Assert.Null(sut.UpdatedAt);
    Assert.Null(sut.UpdatedBy);
    Assert.NotEqual(Guid.Empty, sut.Id.Value);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void Create_BlankName_Throws(string? name)
  {
    Assert.Throws<ArgumentException>(() => RoleAggregate.Create(name!, null, null, null, Guid.NewGuid()));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void Create_BlankOptionals_BecomeNull(string? blank)
  {
    var sut = RoleAggregate.Create("Role", blank, blank, blank, Guid.NewGuid());

    Assert.Null(sut.Description);
    Assert.Null(sut.Color);
    Assert.Null(sut.Icon);
  }

  [Fact]
  public void Update_ReplacesFieldsAndStampsUpdatedBy()
  {
    var sut = RoleAggregate.Create("Role", "d", "c", "i", Guid.NewGuid());
    var by = Guid.NewGuid();

    sut.Update("  Gestor  ", "  nova desc  ", "  #000  ", "  gear  ", by);

    Assert.Equal("Gestor", sut.Name);
    Assert.Equal("nova desc", sut.Description);
    Assert.Equal("#000", sut.Color);
    Assert.Equal("gear", sut.Icon);
    Assert.Equal(by, sut.UpdatedBy);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void Update_BlankName_PreservesExistingName()
  {
    var sut = RoleAggregate.Create("Original", null, null, null, Guid.NewGuid());

    sut.Update("   ", "d", null, null, Guid.NewGuid());

    Assert.Equal("Original", sut.Name);
  }

  [Fact]
  public void Update_BlankOptionals_SetNull()
  {
    var sut = RoleAggregate.Create("Role", "d", "c", "i", Guid.NewGuid());

    sut.Update("Role", "  ", "  ", "  ", Guid.NewGuid());

    Assert.Null(sut.Description);
    Assert.Null(sut.Color);
    Assert.Null(sut.Icon);
  }

  [Fact]
  public void Deactivate_SetsInactiveAndStamps()
  {
    var sut = RoleAggregate.Create("Role", null, null, null, Guid.NewGuid());
    var by = Guid.NewGuid();

    sut.Deactivate(by);

    Assert.False(sut.IsActive);
    Assert.Equal(by, sut.UpdatedBy);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void Activate_SetsActiveAndStamps()
  {
    var sut = RoleAggregate.Create("Role", null, null, null, Guid.NewGuid());
    sut.Deactivate(Guid.NewGuid());
    var by = Guid.NewGuid();

    sut.Activate(by);

    Assert.True(sut.IsActive);
    Assert.Equal(by, sut.UpdatedBy);
    Assert.NotNull(sut.UpdatedAt);
  }
}
