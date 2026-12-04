using PeopleBudget.Orchestrator.Hooks.Application;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

public class MongoReviewGuardHookTests
{
  private readonly IExecutionState _state = Substitute.For<IExecutionState>();
  private readonly IWorkspace _workspace = Substitute.For<IWorkspace>();
  private readonly IProcessRunner _processes = Substitute.For<IProcessRunner>();
  private readonly IMongoReviewGateClient _gate = Substitute.For<IMongoReviewGateClient>();

  public MongoReviewGuardHookTests()
  {
    _state.HasActiveExecution.Returns(true);
    _state.ExecutionId.Returns("exec-test");
    _workspace.ProjectRoot.Returns(Path.GetTempPath());
    _processes.Run("git", Arg.Any<string>(), Arg.Any<string>(), 10).Returns(new ProcResult(0, "head", ""));
    _processes.Run("git", "diff --cached --name-only -z --no-renames", Arg.Any<string>(), 10)
      .Returns(new ProcResult(0, "Infra/Repositories/EmployeeRepository.cs\0", ""));
    _processes.Run("git", "remote get-url origin", Arg.Any<string>(), 10)
      .Returns(new ProcResult(0, "https://dev.azure.com/org/project/_git/hr-management.git\n", ""));
    _gate.Check(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(new MongoReviewGateResult(true, "ok"));
  }

  private HookDecision Execute(string command) => new MongoReviewGuardHook(_state, _workspace, _processes, _gate)
    .Execute(new HookPayload(Command: command));

  [Fact]
  public void AllowsOnlyAnApprovedPreparedIndex()
  {
    Assert.Equal(EHookAction.Allow, Execute("git commit -n -m \"mongo review\"").Action);
    _gate.Received(1).Check("exec-test", "hr-management", Arg.Any<string>());
    _gate.Check(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(new MongoReviewGateResult(false, "index mudou"));
    Assert.Equal(EHookAction.Block, Execute("git commit -n -m \"changed\"").Action);
  }

  [Theory]
  [InlineData("git commit -an -m change")]
  [InlineData("git commit -n --all -m change")]
  [InlineData("git commit -n -m change file.cs")]
  [InlineData("git commit -n --only file.cs")]
  [InlineData("git add file.cs && git commit -n -m change")]
  [InlineData("cd other; git commit -n -m change")]
  public void RejectsCommandsThatMayChangeTheIndexAfterInspection(string command)
  {
    Assert.Equal(EHookAction.Block, Execute(command).Action);
    _gate.DidNotReceiveWithAnyArgs().Check(default!, default!, default!);
  }

  [Fact]
  public void MessageContentsAreNotParsedAsCommitOptions()
    => Assert.Equal(EHookAction.Allow, Execute("git commit -n -m \"--all\"").Action);

  [Theory]
  [InlineData("git status")]
  [InlineData("echo \"git commit\"")]
  public void OtherCommandsDoNotCallTheApi(string command)
  {
    Assert.Equal(EHookAction.Allow, Execute(command).Action);
    _gate.DidNotReceiveWithAnyArgs().Check(default!, default!, default!);
  }

  [Fact]
  public void NoActiveExecutionDoesNotCallTheApi()
  {
    _state.HasActiveExecution.Returns(false);
    Assert.Equal(EHookAction.Allow, Execute("git commit -n -m change").Action);
    _gate.DidNotReceiveWithAnyArgs().Check(default!, default!, default!);
  }

  [Fact]
  public void GitFailureBlocksWithoutApprovingAnUnknownRevision()
  {
    _processes.Run("git", "ls-files --stage -z", Arg.Any<string>(), 10).Returns(new ProcResult(1, "", "error"));
    Assert.Equal(EHookAction.Block, Execute("git commit -n -m change").Action);
  }

  [Fact]
  public void DirectoryOptionIsUsedForAllGitReads()
  {
    var target = Path.Combine(Path.GetTempPath(), "mongo-review-other");
    Assert.Equal(EHookAction.Allow, Execute("git -C mongo-review-other commit -n -m change").Action);
    _processes.Received(1).Run("git", "rev-parse HEAD", target, 10);
  }

  [Theory]
  [InlineData(null, "git commit -n -m frontend")]
  [InlineData("Harness", "git add src/mask.directive.ts && git commit -n -m frontend")]
  [InlineData("FrontendSpecialist", "git add src/mask.directive.ts && git commit -n -m frontend")]
  [InlineData("ExpertDeveloper", "git commit -n -m frontend")]
  [InlineData("frontend", "git commit -an -m frontend")]
  public void FrontendDiffNeverRequestsMongoRegardlessOfAgentIdentity(string? agent, string command)
  {
    _state.ActiveAgent.Returns(agent);
    _processes.Run("git", "diff --cached --name-only -z --no-renames", Arg.Any<string>(), 10)
      .Returns(new ProcResult(0, "src/mask.directive.ts\0src/mask.directive.spec.ts\0package.json\0", ""));
    _processes.Run("git", "diff HEAD --name-only -z --no-renames", Arg.Any<string>(), 10)
      .Returns(new ProcResult(0, "src/mask.directive.ts\0", ""));
    _processes.Run("git", "ls-files --others --exclude-standard -z", Arg.Any<string>(), 10)
      .Returns(new ProcResult(0, "src/new.component.ts\0", ""));
    Assert.Equal(EHookAction.Allow, Execute(command).Action);
    _gate.DidNotReceiveWithAnyArgs().Check(default!, default!, default!);
    _processes.DidNotReceive().Run("git", "rev-parse HEAD", Arg.Any<string>(), 10);
  }

  [Fact]
  public void CompoundFrontendCommandUsesTheActualTargetDirectory()
  {
    var root = Path.Combine(Path.GetTempPath(), "frontend-repo");
    _processes.Run("git", "diff --cached --name-only -z --no-renames", root, 10)
      .Returns(new ProcResult(0, "src/mask.directive.ts\0", ""));
    Assert.Equal(EHookAction.Allow, Execute($"cd \"{root}\" && git add src/mask.directive.ts && git commit -n -m frontend").Action);
    _gate.DidNotReceiveWithAnyArgs().Check(default!, default!, default!);
    _processes.Received().Run("git", "diff --cached --name-only -z --no-renames", root, 10);
  }

  [Fact]
  public void FrontendRoleDoesNotBypassReviewOfAnActualBackendRepositoryChange()
  {
    _state.ActiveAgent.Returns("FrontendSpecialist");
    _gate.Check(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(new MongoReviewGateResult(false, "parecer pendente"));
    Assert.Equal(EHookAction.Block, Execute("git commit -n -m backend").Action);
    _gate.Received(1).Check("exec-test", "hr-management", Arg.Any<string>());
  }

  [Fact]
  public void BackendHandlerWithoutDataAccessDoesNotRequestReview()
  {
    _processes.Run("git", "diff --cached --name-only -z --no-renames", Arg.Any<string>(), 10)
      .Returns(new ProcResult(0, "Application/Handlers/LabelHandler.cs\0", ""));
    Assert.Equal(EHookAction.Allow, Execute("git commit -n -m label").Action);
    _gate.DidNotReceiveWithAnyArgs().Check(default!, default!, default!);
  }

  [Fact]
  public void RemovingMongoAccessStillRequiresReviewOfTheBeforeVersion()
  {
    _processes.Run("git", "diff --cached --name-only -z --no-renames", Arg.Any<string>(), 10)
      .Returns(new ProcResult(0, "Application/Handlers/Handler.cs\0", ""));
    _processes.Run("git", "show \"HEAD:Application/Handlers/Handler.cs\"", Arg.Any<string>(), 10)
      .Returns(new ProcResult(0, "IMongoCollection<Employee> collection;", ""));
    Assert.Equal(EHookAction.Allow, Execute("git commit -n -m remove").Action);
    _gate.Received(1).Check("exec-test", "hr-management", Arg.Any<string>());
  }
}
