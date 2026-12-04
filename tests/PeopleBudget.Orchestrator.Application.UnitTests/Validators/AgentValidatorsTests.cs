using PeopleBudget.Orchestrator.Application.Commands.Agents;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Validators.Agents;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Validators;

// Cobre os 3 validators de Agents: um caso valido + um invalido por regra.
public class AgentValidatorsTests
{
  // ── AddInstructionCommandValidator ────────────────────────────────────────

  private static AddInstructionCommand ValidAddInstruction()
    => new(Guid.NewGuid().ToString(), new AddInstructionRequest("Comportamento", "Sempre em PT-BR.", 0));

  [Fact]
  public void AddInstruction_ValidCommand_Passes()
  {
    var validator = new AddInstructionCommandValidator();

    var result = validator.Validate(ValidAddInstruction());

    Assert.True(result.IsValid);
  }

  [Fact]
  public void AddInstruction_EmptyAgentId_Fails()
  {
    var validator = new AddInstructionCommandValidator();
    var cmd = ValidAddInstruction() with { AgentId = "" };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("AgentId"));
  }

  [Fact]
  public void AddInstruction_NonGuidAgentId_Fails()
  {
    var validator = new AddInstructionCommandValidator();
    var cmd = ValidAddInstruction() with { AgentId = "nao-e-guid" };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("AgentId"));
  }

  [Fact]
  public void AddInstruction_EmptyCategory_Fails()
  {
    var validator = new AddInstructionCommandValidator();
    var cmd = ValidAddInstruction() with { Request = new AddInstructionRequest("", "conteudo", 0) };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Category"));
  }

  [Fact]
  public void AddInstruction_CategoryTooLong_Fails()
  {
    var validator = new AddInstructionCommandValidator();
    var cmd = ValidAddInstruction() with { Request = new AddInstructionRequest(new string('x', 101), "conteudo", 0) };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Category"));
  }

  [Fact]
  public void AddInstruction_EmptyContent_Fails()
  {
    var validator = new AddInstructionCommandValidator();
    var cmd = ValidAddInstruction() with { Request = new AddInstructionRequest("Comportamento", "", 0) };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Content"));
  }

  [Fact]
  public void AddInstruction_NegativeOrder_Fails()
  {
    var validator = new AddInstructionCommandValidator();
    var cmd = ValidAddInstruction() with { Request = new AddInstructionRequest("Comportamento", "conteudo", -1) };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Order"));
  }

  // ── CreateAgentCommandValidator ───────────────────────────────────────────

  private static CreateAgentCommand ValidCreateAgent()
    => new(new CreateAgentRequest("Arquiteto", "Desenha a solucao."), Guid.NewGuid());

  [Fact]
  public void CreateAgent_ValidCommand_Passes()
  {
    var validator = new CreateAgentCommandValidator();

    var result = validator.Validate(ValidCreateAgent());

    Assert.True(result.IsValid);
  }

  [Fact]
  public void CreateAgent_EmptyName_Fails()
  {
    var validator = new CreateAgentCommandValidator();
    var cmd = ValidCreateAgent() with
    {
      Request = ValidCreateAgent().Request with { Name = "" }
    };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Name"));
  }

  [Fact]
  public void CreateAgent_NameTooLong_Fails()
  {
    var validator = new CreateAgentCommandValidator();
    var cmd = ValidCreateAgent() with
    {
      Request = ValidCreateAgent().Request with { Name = new string('n', 201) }
    };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Name"));
  }

  [Fact]
  public void CreateAgent_EmptyDescription_Fails()
  {
    var validator = new CreateAgentCommandValidator();
    var cmd = ValidCreateAgent() with
    {
      Request = ValidCreateAgent().Request with { Description = "" }
    };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Description"));
  }

  [Fact]
  public void CreateAgent_DescriptionTooLong_Fails()
  {
    var validator = new CreateAgentCommandValidator();
    var cmd = ValidCreateAgent() with
    {
      Request = ValidCreateAgent().Request with { Description = new string('d', 2001) }
    };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Description"));
  }

  // ── UpdateAgentCommandValidator ───────────────────────────────────────────

  private static UpdateAgentCommand ValidUpdateAgent()
    => new(Guid.NewGuid().ToString(), new UpdateAgentRequest("Arquiteto", "Desenha a solucao."), Guid.NewGuid());

  [Fact]
  public void UpdateAgent_ValidCommand_Passes()
  {
    var validator = new UpdateAgentCommandValidator();

    var result = validator.Validate(ValidUpdateAgent());

    Assert.True(result.IsValid);
  }

  [Fact]
  public void UpdateAgent_NonGuidId_Fails()
  {
    var validator = new UpdateAgentCommandValidator();
    var cmd = ValidUpdateAgent() with { Id = "abc" };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Id"));
  }

  [Fact]
  public void UpdateAgent_EmptyName_Fails()
  {
    var validator = new UpdateAgentCommandValidator();
    var cmd = ValidUpdateAgent() with
    {
      Request = ValidUpdateAgent().Request with { Name = "" }
    };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Name"));
  }

  [Fact]
  public void UpdateAgent_EmptyDescription_Fails()
  {
    var validator = new UpdateAgentCommandValidator();
    var cmd = ValidUpdateAgent() with
    {
      Request = ValidUpdateAgent().Request with { Description = "" }
    };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Description"));
  }
}
