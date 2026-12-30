using AwesomeAssertions;

namespace StevanFreeborn.Elm.Tui.Tests;

public sealed class TerminalSubsTests
{
  private sealed class FakeTerminalInput(
    IEnumerable<ConsoleKeyInfo> keys,
    TerminalSize initialSize,
    IEnumerable<TerminalSize>? subsequentSizes = null
  ) : ITerminalInput
  {
    private readonly Queue<ConsoleKeyInfo> _keys = new(keys);
    private readonly Queue<TerminalSize> _subsequentSizes = new(subsequentSizes ?? []);
    private TerminalSize _size = initialSize;

    public bool KeyAvailable => _keys.Count > 0;

    public ConsoleKeyInfo ReadKey(bool intercept)
    {
      return _keys.Dequeue();
    }

    public TerminalSize GetSize()
    {
      var current = _size;
      if (_subsequentSizes.TryDequeue(out var next))
      {
        _size = next;
      }

      return current;
    }
  }

  private sealed record InputModel(string Typed, TerminalSize Size);

  private abstract record InputMsg;
  private sealed record KeyMsg(ConsoleKeyInfo Key) : InputMsg;
  private sealed record ResizeMsg(TerminalSize Size) : InputMsg;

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

  private sealed class InputProgram(ITerminalInput input) : IElmProgram<InputModel, InputMsg, string>
  {
    public (InputModel Model, Cmd<InputMsg> Cmd) Init()
    {
      return (new InputModel(string.Empty, input.GetSize()), Cmd.None<InputMsg>());
    }

    public (InputModel Model, Cmd<InputMsg> Cmd) Update(InputModel model, InputMsg msg)
    {
      return msg switch
      {
        KeyMsg { Key.Key: ConsoleKey.Escape } => (model, Cmd.Quit<InputMsg>()),
        KeyMsg { Key.KeyChar: var ch } => (model with { Typed = model.Typed + ch }, Cmd.None<InputMsg>()),
        ResizeMsg { Size: var size } => (model with { Size = size }, Cmd.None<InputMsg>()),
        _ => (model, Cmd.None<InputMsg>()),
      };
    }

    public string View(InputModel model)
    {
      return $"{model.Typed}|{model.Size.Width}x{model.Size.Height}";
    }

    public Sub<InputMsg> Subscriptions(InputModel model)
    {
      return Sub.Batch(
        TerminalSubs.Keys<InputMsg>(input, k => new KeyMsg(k)),
        TerminalSubs.Resize<InputMsg>(input, s => new ResizeMsg(s), TimeSpan.FromMilliseconds(15))
      );
    }
  }

  [Fact]
  public async Task KeysSubscription_DispatchesKeySequenceUntilQuit()
  {
    var keys = new[]
    {
      new ConsoleKeyInfo('h', ConsoleKey.H, false, false, false),
      new ConsoleKeyInfo('i', ConsoleKey.I, false, false, false),
      new ConsoleKeyInfo('\0', ConsoleKey.Escape, false, false, false),
    };
    var input = new FakeTerminalInput(keys, new TerminalSize(80, 24));
    var renderer = new RecordingRenderer();

    await ElmRuntime.RunAsync(new InputProgram(input), renderer, CancellationToken.None);

    renderer.Frames.Should().Equal("|80x24", "h|80x24", "hi|80x24");
  }

  [Fact]
  public async Task ResizeSubscription_DispatchesNewTerminalDimensions()
  {
    var input = new FakeTerminalInput(
      [],
      new TerminalSize(80, 24),
      [new TerminalSize(80, 24), new TerminalSize(120, 40)]
    );
    var renderer = new RecordingRenderer();
    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

    var program = new ResizeQuitProgram(input);

    await ElmRuntime.RunAsync(program, renderer, cts.Token);

    renderer.Frames.Should().Contain(["80x24", "120x40"]);
  }

  private sealed class ResizeQuitProgram(ITerminalInput input) : IElmProgram<TerminalSize, TerminalSize, string>
  {
    public (TerminalSize Model, Cmd<TerminalSize> Cmd) Init()
    {
      return (input.GetSize(), Cmd.None<TerminalSize>());
    }

    public (TerminalSize Model, Cmd<TerminalSize> Cmd) Update(TerminalSize model, TerminalSize msg)
    {
      return (msg, Cmd.Quit<TerminalSize>());
    }

    public string View(TerminalSize model)
    {
      return $"{model.Width}x{model.Height}";
    }

    public Sub<TerminalSize> Subscriptions(TerminalSize model)
    {
      return TerminalSubs.Resize(input, s => s, TimeSpan.FromMilliseconds(10));
    }
  }
}