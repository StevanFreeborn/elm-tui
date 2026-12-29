using AwesomeAssertions;

namespace StevanFreeborn.Elm.Tui.Tests;

public sealed class ElmRuntimeTests
{
  private sealed record CounterModel(int Count, bool SubActive);

  private abstract record CounterMsg;
  private sealed record Increment : CounterMsg;
  private sealed record IncrementAsync : CounterMsg;
  private sealed record SubTick : CounterMsg;
  private sealed record Stop : CounterMsg;

  private sealed class RecordingRenderer : IRenderer<string>
  {
    public List<string> Frames { get; } = [];

    public Task RunAsync(Func<Func<string, ValueTask>, CancellationToken, Task> appLoop, CancellationToken cancellationToken)
    {
      return appLoop(view =>
      {
        Frames.Add(view);
        return ValueTask.CompletedTask;
      }, cancellationToken);
    }
  }

  private sealed class CounterProgram : IElmProgram<CounterModel, CounterMsg, string>
  {
    public (CounterModel Model, Cmd<CounterMsg> Cmd) Init() =>
      (new CounterModel(0, false), Cmd.OfMsg<CounterMsg>(new Increment()));

    public (CounterModel Model, Cmd<CounterMsg> Cmd) Update(CounterModel model, CounterMsg msg) => msg switch
    {
      Increment => (
        model with { Count = model.Count + 1 },
        model.Count + 1 == 1 ? Cmd.OfMsg<CounterMsg>(new IncrementAsync()) : Cmd.Quit<CounterMsg>()
      ),
      IncrementAsync => (
        model,
        Cmd.OfTask<CounterMsg>(async _ =>
        {
          await Task.Yield();
          return new Increment();
        })
      ),
      Stop => (model, Cmd.Quit<CounterMsg>()),
      _ => (model, Cmd.None<CounterMsg>()
    ),
    };

    public string View(CounterModel model) => $"count={model.Count}";
  }

  private sealed class SubLifecycleProgram(Action onStarted, Action onStopped) : IElmProgram<CounterModel, CounterMsg, string>
  {
    public (CounterModel Model, Cmd<CounterMsg> Cmd) Init() =>
      (new CounterModel(0, true), Cmd.None<CounterMsg>());

    public (CounterModel Model, Cmd<CounterMsg> Cmd) Update(CounterModel model, CounterMsg msg) => msg switch
    {
      SubTick => (model with { Count = 10, SubActive = false }, Cmd.OfMsg<CounterMsg>(new Stop())),
      Stop => (model, Cmd.Quit<CounterMsg>()),
      _ => (model, Cmd.None<CounterMsg>()),
    };

    public string View(CounterModel model) => $"count={model.Count}";

    public Sub<CounterMsg> Subscriptions(CounterModel model)
    {
      if (model.SubActive is false)
      {
        return Sub.None<CounterMsg>();
      }

      return Sub.Create<CounterMsg>("ticker", async (dispatch, ct) =>
      {
        onStarted();

        try
        {
          await dispatch(new SubTick());
          await Task.Delay(Timeout.Infinite, ct);
        }
        catch (OperationCanceledException)
        {
          onStopped();
        }
      });
    }
  }

  private sealed class ThrowingCommandProgram : IElmProgram<int, string, string>
  {
    public (int Model, Cmd<string> Cmd) Init() =>
      (0, Cmd.OfEffect<string>(async (dispatch, _) =>
      {
        await dispatch("quit");
        throw new InvalidOperationException("cmd-boom");
      }));

    public (int Model, Cmd<string> Cmd) Update(int model, string msg) =>
      msg == "quit" ? (model, Cmd.Quit<string>()) : (model, Cmd.None<string>());

    public string View(int model) => model.ToString(System.Globalization.CultureInfo.InvariantCulture);
  }

  private sealed class ThrowingSubProgram : IElmProgram<int, string, string>
  {
    public (int Model, Cmd<string> Cmd) Init() => (0, Cmd.None<string>());

    public (int Model, Cmd<string> Cmd) Update(int model, string msg) =>
      msg == "quit" ? (model, Cmd.Quit<string>()) : (model, Cmd.None<string>());

    public string View(int model) => model.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public Sub<string> Subscriptions(int model) =>
      Sub.Create<string>("bad-sub", (_, _) => throw new InvalidOperationException("sub-boom"));
  }

  [Fact]
  public async Task RunAsync_ExecutesInitUpdateAndRendersViewsUntilQuit()
  {
    var renderer = new RecordingRenderer();
    var program = new CounterProgram();

    await ElmRuntime.RunAsync(program, renderer, CancellationToken.None);

    renderer.Frames.Should().Equal("count=0", "count=1", "count=2");
  }

  [Fact]
  public async Task RunAsync_StartsAndStopsSubscriptionsBasedOnModel()
  {
    var started = false;
    var stopped = false;

    var renderer = new RecordingRenderer();
    var program = new SubLifecycleProgram(
      () => started = true,
      () => stopped = true
    );

    await ElmRuntime.RunAsync(program, renderer, CancellationToken.None);

    started.Should().BeTrue();
    stopped.Should().BeTrue();
    renderer.Frames.Should().Contain("count=10");
  }

  [Fact]
  public async Task RunAsync_RoutesUnhandledCommandExceptionToOnError()
  {
    var errors = new List<Exception>();
    var renderer = new RecordingRenderer();

    await ElmRuntime.RunAsync(
      new ThrowingCommandProgram(),
      renderer,
      onError: ex => errors.Add(ex),
      cancellationToken: CancellationToken.None
    );

    var error = errors.Should().ContainSingle().Subject;
    error.Should().BeOfType<InvalidOperationException>();
    error.Message.Should().Be("cmd-boom");
  }

  [Fact]
  public async Task RunAsync_RoutesUnhandledSubscriptionExceptionToOnError()
  {
    var tcs = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
    var renderer = new RecordingRenderer();
    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));

    await ElmRuntime.RunAsync(
      new ThrowingSubProgram(),
      renderer,
      onError: ex =>
      {
        tcs.TrySetResult(ex);
        cts.CancelAfter(0);
      },
      cancellationToken: cts.Token
    );

    var error = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
    error.Should().BeOfType<InvalidOperationException>();
    error.Message.Should().Be("sub-boom");
  }
}
