using AwesomeAssertions;

namespace StevanFreeborn.Elm.Tui.Tests;

public sealed class SubTests
{
  [Fact]
  public void None_HasNoEntries()
  {
    Sub.None<string>().Entries.Should().BeEmpty();
  }

  [Fact]
  public void Create_ContainsSingleKeyedEntry()
  {
    var sub = Sub.Create<string>("tick", (_, _) => Task.CompletedTask);

    var entry = sub.Entries.Should().ContainSingle().Subject;
    entry.Key.Should().Be("tick");
  }

  [Fact]
  public void Batch_FlattensEntries()
  {
    var sub = Sub.Batch(
      Sub.Create<string>("a", (_, _) => Task.CompletedTask),
      Sub.None<string>(),
      Sub.Create<string>("b", (_, _) => Task.CompletedTask)
    );

    sub.Entries.Select(e => e.Key).Should().Equal("a", "b");
  }

  [Fact]
  public async Task Map_TransformsDispatchedMessagesAndPreservesKey()
  {
    var dispatched = new List<string>();
    var childSub = Sub.Create<int>("counter", async (dispatch, _) => await dispatch(99));
    var parentSub = childSub.Map(n => $"v={n}");

    var entry = parentSub.Entries.Should().ContainSingle().Subject;
    entry.Key.Should().Be("counter");

    await entry.RunAsync(msg =>
    {
      dispatched.Add(msg);
      return ValueTask.CompletedTask;
    }, CancellationToken.None);

    dispatched.Should().Equal("v=99");
  }
}