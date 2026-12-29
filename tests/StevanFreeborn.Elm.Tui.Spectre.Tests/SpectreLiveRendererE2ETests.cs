using AwesomeAssertions;

using Spectre.Console;
using Spectre.Console.Rendering;

namespace StevanFreeborn.Elm.Tui.Spectre.Tests;

public sealed class SpectreLiveRendererE2ETests
{
  private sealed class FakeTerminalInput(IEnumerable<ConsoleKeyInfo> keys) : ITerminalInput
  {
    private readonly Queue<ConsoleKeyInfo> _keys = new(keys);

    public bool KeyAvailable => _keys.Count > 0;

    public ConsoleKeyInfo ReadKey(bool intercept)
    {
      return _keys.Dequeue();
    }

    public TerminalSize GetSize()
    {
      return new(80, 24);
    }
  }

  private sealed record CounterModel(int Count);

  private sealed class InteractiveCounterProgram(ITerminalInput input) : IElmProgram<CounterModel, ConsoleKeyInfo, IRenderable>
  {
    public (CounterModel Model, Cmd<ConsoleKeyInfo> Cmd) Init()
    {
      return (new CounterModel(0), Cmd.None<ConsoleKeyInfo>());
    }

    public (CounterModel Model, Cmd<ConsoleKeyInfo> Cmd) Update(CounterModel model, ConsoleKeyInfo msg)
    {
      return msg.Key switch
      {
        ConsoleKey.UpArrow => (model with { Count = model.Count + 1 }, Cmd.None<ConsoleKeyInfo>()),
        ConsoleKey.DownArrow => (model with { Count = model.Count - 1 }, Cmd.None<ConsoleKeyInfo>()),
        ConsoleKey.Q => (model, Cmd.Quit<ConsoleKeyInfo>()),
        _ => (model, Cmd.None<ConsoleKeyInfo>()),
      };
    }

    public IRenderable View(CounterModel model)
    {
      return new Panel(new Text($"Counter: {model.Count}")).Header("E2E");
    }

    public Sub<ConsoleKeyInfo> Subscriptions(CounterModel model)
    {
      return TerminalSubs.Keys(input, k => k);
    }
  }

  private static (IAnsiConsole Console, StringWriter Output) CreateAnsiConsole(int width = 80, int height = 24)
  {
    var writer = new StringWriter();
    var console = AnsiConsole.Create(new AnsiConsoleSettings
    {
      Ansi = AnsiSupport.Yes,
      ColorSystem = ColorSystemSupport.TrueColor,
      Interactive = InteractionSupport.Yes,
      Out = new AnsiConsoleOutput(writer),
    });

    console.Profile.Width = width;
    console.Profile.Height = height;

    return (console, writer);
  }

  [Fact]
  public async Task EndToEnd_InteractiveKeys_EmitsAlternateScreenLiveFramesAndRestoresTerminal()
  {
    var (console, writer) = CreateAnsiConsole();
    var input = new FakeTerminalInput([
      new ConsoleKeyInfo('\0', ConsoleKey.UpArrow, false, false, false),
      new ConsoleKeyInfo('\0', ConsoleKey.UpArrow, false, false, false),
      new ConsoleKeyInfo('\0', ConsoleKey.DownArrow, false, false, false),
      new ConsoleKeyInfo('q', ConsoleKey.Q, false, false, false),
    ]);

    var renderer = new SpectreLiveRenderer(console, useAlternateScreen: true);
    await ElmRuntime.RunAsync(new InteractiveCounterProgram(input), renderer, CancellationToken.None);

    var raw = writer.ToString();

    raw.Should().Contain("\e[?1049h\e[2J\e[H\e[?25l\e[?7l");
    raw.Should().Contain("Counter: 0");
    raw.Should().Contain("Counter: 1");
    raw.Should().Contain("Counter: 2");
    raw.Should().EndWith("\e[?7h\e[?25h\e[?1049l");
  }

  [Fact]
  public async Task EndToEnd_AlwaysRestoresCursorAndAlternateScreenOnException()
  {
    var (console, writer) = CreateAnsiConsole();
    var renderer = new SpectreLiveRenderer(console, useAlternateScreen: true);

    var act = () => renderer.RunAsync((_, _) => throw new InvalidOperationException("boom"), CancellationToken.None);
    await act.Should().ThrowAsync<InvalidOperationException>();

    var raw = writer.ToString();
    raw.Should().Contain("\e[?1049h\e[2J\e[H\e[?25l\e[?7l");
    raw.Should().EndWith("\e[?7h\e[?25h\e[?1049l");
  }

  [Fact]
  public async Task EndToEnd_TerminalResize_ClearsScreenAndRedrawsCleanly()
  {
    var (console, writer) = CreateAnsiConsole(80, 24);
    var renderer = new SpectreLiveRenderer(console, useAlternateScreen: true);

    await renderer.RunAsync(async (render, _) =>
    {
      await render(new Text("before-resize"));
      console.Profile.Width = 120;
      console.Profile.Height = 40;
      await render(new Text("after-resize"));
    }, CancellationToken.None);

    var raw = writer.ToString();

    raw.Should().Contain("\e[2J\e[H");
    raw.Should().Contain("before-resize");
    raw.Should().Contain("after-resize");
  }
}
