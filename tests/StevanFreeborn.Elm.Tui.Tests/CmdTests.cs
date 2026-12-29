using AwesomeAssertions;

namespace StevanFreeborn.Elm.Tui.Tests;

public sealed class CmdTests
{
  [Fact]
  public async Task None_DoesNotDispatchAnyMessage()
  {
    var dispatched = new List<string>();
    var cmd = Cmd.None<string>();

    await cmd.ExecuteAsync(msg =>
    {
      dispatched.Add(msg);
      return ValueTask.CompletedTask;
    }, CancellationToken.None);

    dispatched.Should().BeEmpty();
  }

  [Fact]
  public async Task OfMsg_DispatchesSingleMessage()
  {
    var dispatched = new List<string>();
    var cmd = Cmd.OfMsg("hello");

    await cmd.ExecuteAsync(msg =>
    {
      dispatched.Add(msg);
      return ValueTask.CompletedTask;
    }, CancellationToken.None);

    dispatched.Should().Equal("hello");
  }

  [Fact]
  public async Task OfTask_DispatchesReturnedMessage()
  {
    var dispatched = new List<int>();
    var cmd = Cmd.OfTask(async _ =>
    {
      await Task.Yield();
      return 42;
    });

    await cmd.ExecuteAsync(msg =>
    {
      dispatched.Add(msg);
      return ValueTask.CompletedTask;
    }, CancellationToken.None);

    dispatched.Should().Equal(42);
  }

  [Fact]
  public async Task Batch_ExecutesAllCommands()
  {
    var dispatched = new System.Collections.Concurrent.ConcurrentBag<string>();
    var cmd = Cmd.Batch(
      Cmd.OfMsg("a"),
      Cmd.None<string>(),
      Cmd.OfTask(_ => Task.FromResult("b"))
    );

    await cmd.ExecuteAsync(msg =>
    {
      dispatched.Add(msg);
      return ValueTask.CompletedTask;
    }, CancellationToken.None);

    dispatched.Should().HaveCount(2);
    dispatched.Should().Contain(["a", "b"]);
  }

  [Fact]
  public async Task Map_TransformsDispatchedMessages()
  {
    var dispatched = new List<string>();
    var childCmd = Cmd.OfMsg(7);
    var parentCmd = childCmd.Map(n => $"num:{n}");

    await parentCmd.ExecuteAsync(msg =>
    {
      dispatched.Add(msg);
      return ValueTask.CompletedTask;
    }, CancellationToken.None);

    dispatched.Should().Equal("num:7");
  }

  [Fact]
  public void Quit_SetsIsQuitFlag()
  {
    Cmd.Quit<string>().IsQuit.Should().BeTrue();
    Cmd.None<string>().IsQuit.Should().BeFalse();
    Cmd.Batch(Cmd.OfMsg("x"), Cmd.Quit<string>()).IsQuit.Should().BeTrue();
  }
}
