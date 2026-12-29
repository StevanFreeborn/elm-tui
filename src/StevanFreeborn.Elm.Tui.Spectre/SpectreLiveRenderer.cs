using Spectre.Console;
using Spectre.Console.Rendering;

namespace StevanFreeborn.Elm.Tui.Spectre;

/// <summary>
/// Renders <see cref="IRenderable"/> views from an <see cref="IElmProgram{TModel, TMsg, TView}"/>
/// using direct alternate-screen rendering with explicit row positioning to prevent resize artifacts.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="SpectreLiveRenderer"/> class.
/// </remarks>
/// <param name="console">The Spectre.Console instance to render to. Defaults to <see cref="AnsiConsole.Console"/>.</param>
/// <param name="useAlternateScreen">Whether to enter and exit the terminal alternate screen buffer.</param>
public sealed class SpectreLiveRenderer(IAnsiConsole? console = null, bool useAlternateScreen = true) : IRenderer<IRenderable>
{
  private readonly IAnsiConsole _console = console ?? AnsiConsole.Console;
  private readonly bool _useAlternateScreen = useAlternateScreen;
  private readonly bool _useDefaultConsole = console is null;

  /// <inheritdoc />
  public async Task RunAsync(
    Func<Func<IRenderable, ValueTask>, CancellationToken, Task> appLoop,
    CancellationToken cancellationToken
  )
  {
    ArgumentNullException.ThrowIfNull(appLoop);

    using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    ConsoleCancelEventHandler? cancelHandler = null;

    if (_useDefaultConsole)
    {
      cancelHandler = (_, e) =>
      {
        e.Cancel = true;
        linkedCts.Cancel();
      };

      Console.CancelKeyPress += cancelHandler;
    }

    if (_useAlternateScreen)
    {
      _console.Write(new ControlCode("\e[?1049h\e[2J\e[H\e[?25l\e[?7l"));
      await _console.Profile.Out.Writer.FlushAsync(CancellationToken.None).ConfigureAwait(false);
    }

    try
    {
      var lastWidth = _console.Profile.Width;
      var lastHeight = _console.Profile.Height;

      await appLoop(view =>
      {
        if (_useAlternateScreen)
        {
          if (_useDefaultConsole)
          {
            try
            {
              _console.Profile.Width = Math.Max(1, Console.WindowWidth);
              _console.Profile.Height = Math.Max(1, Console.WindowHeight);
            }
            catch (IOException)
            {
              // Ignore transient resize races across platforms.
            }
          }

          var currentWidth = _console.Profile.Width;
          var currentHeight = _console.Profile.Height;

          if (currentWidth != lastWidth || currentHeight != lastHeight)
          {
            lastWidth = currentWidth;
            lastHeight = currentHeight;
            _console.Write(new ControlCode("\e[2J\e[H"));
          }

          var options = RenderOptions.Create(_console, _console.Profile.Capabilities);
          var lines = Segment.SplitLines(view.Render(options, currentWidth));
          var maxRows = Math.Min(lines.Count, currentHeight);

          for (var i = 0; i < maxRows; i++)
          {
            _console.Write(new PositionedLineRenderable(i + 1, lines[i], currentWidth));
          }

          if (maxRows < currentHeight)
          {
            _console.Write(new ControlCode($"\e[{maxRows + 1};1H\e[J"));
          }
        }
        else
        {
          _console.Write(view);
        }

        return ValueTask.CompletedTask;
      }, linkedCts.Token).ConfigureAwait(false);
    }
    finally
    {
      if (_useAlternateScreen)
      {
        _console.Write(new ControlCode("\e[?7h\e[?25h\e[?1049l"));
        await _console.Profile.Out.Writer.FlushAsync(CancellationToken.None).ConfigureAwait(false);
      }

      if (cancelHandler is not null)
      {
        Console.CancelKeyPress -= cancelHandler;
      }
    }
  }

  private sealed class PositionedLineRenderable(int row, SegmentLine line, int consoleWidth) : IRenderable
  {
    public Measurement Measure(RenderOptions options, int maxWidth)
    {
      return new(0, maxWidth);
    }

    public IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
    {
      yield return Segment.Control($"\e[{row};1H");

      var writtenWidth = 0;

      foreach (var segment in line)
      {
        if (segment.IsLineBreak is false)
        {
          writtenWidth += segment.CellCount();
          yield return segment;
        }
      }

      if (writtenWidth < consoleWidth)
      {
        yield return Segment.Control("\e[K");
      }
    }
  }
}