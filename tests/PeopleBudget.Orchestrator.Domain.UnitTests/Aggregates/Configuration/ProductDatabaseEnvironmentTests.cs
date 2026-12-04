using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Configuration;

/// <summary>
/// A chave do ambiente compoe o nome do servidor MCP e o nome das tools no harness, e o host
/// mostrado na tela nao pode carregar usuario e senha.
/// </summary>
public class ProductDatabaseEnvironmentTests
{
  [Theory]
  [InlineData("dev", "dev")]
  [InlineData(" PROD ", "prod")]
  [InlineData("hml-2", "hml-2")]
  public void NormalizeKey_AcceptsShortLowercaseKeys(string input, string expected)
    => Assert.Equal(expected, ProductDatabaseEnvironment.NormalizeKey(input));

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("p")]
  [InlineData("2prod")]
  [InlineData("prod_1")]
  [InlineData("producao-do-cliente-grande")]
  public void NormalizeKey_RejectsWhatCannotBeAServerName(string? input)
    => Assert.Throws<DomainException>(() => ProductDatabaseEnvironment.NormalizeKey(input));

  [Fact]
  public void McpServerName_IsDerivedFromTheKey()
    => Assert.Equal("mongodb-prod", new ProductDatabaseEnvironment { Environment = "prod" }.McpServerName);

  [Theory]
  [InlineData("mongodb+srv://usuario:senha@cluster0.abc.mongodb.net/?retryWrites=true", "cluster0.abc.mongodb.net")]
  [InlineData("mongodb://leitor:s3nh@a@host1:27017,host2:27017/admin?replicaSet=rs0", "host1:27017,host2:27017")]
  [InlineData("mongodb://localhost:27017", "localhost:27017")]
  public void HostOf_DropsCredentialAndParameters(string connection, string expected)
  {
    var host = ProductDatabaseEnvironment.HostOf(connection);

    Assert.Equal(expected, host);
    Assert.DoesNotContain("senha", host);
    Assert.DoesNotContain("s3nh", host);
  }
}
