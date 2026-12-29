namespace StevanFreeborn.Elm.Tui;

/// <summary>
/// Represents the dimensions of the terminal viewport in character cells.
/// </summary>
public readonly record struct TerminalSize(int Width, int Height);

/// <summary>
/// Abstracts terminal keyboard input and viewport size inspection for testability.
/// </summary>
public interface ITerminalInput
{
  /// <summary>
  /// Gets a value indicating whether a key press is available to read without blocking.
  /// </summary>
  bool KeyAvailable { get; }

  /// <summary>
  /// Reads the next key press from the terminal.
  /// </summary>
  ConsoleKeyInfo ReadKey(bool intercept);

  /// <summary>
  /// Gets the current terminal viewport dimensions.
  /// </summary>
  TerminalSize GetSize();
}

/// <summary>
/// Default <see cref="ITerminalInput"/> implementation backed by <see cref="Console"/>.
/// </summary>
public sealed class ConsoleTerminalInput : ITerminalInput
{
  /// <inheritdoc />
  public bool KeyAvailable => Console.IsInputRedirected is false && Console.KeyAvailable;

  /// <inheritdoc />
  public ConsoleKeyInfo ReadKey(bool intercept) => Console.ReadKey(intercept);

  /// <inheritdoc />
  public TerminalSize GetSize()
  {
    try
    {
      return new(Math.Max(1, Console.WindowWidth), Math.Max(1, Console.WindowHeight));
    }
    catch (IOException)
    {
      return new(80, 24);
    }
  }
}

/// <summary>
/// Built-in terminal subscription helpers for keyboard input and terminal resize events.
/// </summary>
public static class TerminalSubs
{
  /// <summary>
  /// Creates a subscription that dispatches key presses from <paramref name="input"/>.
  /// </summary>
  public static Sub<TMsg> Keys<TMsg>(
    ITerminalInput input,
    Func<ConsoleKeyInfo, TMsg> mapKey,
    string key = "elm.tui.keys"
  )
  {
    ArgumentNullException.ThrowIfNull(input);
    ArgumentNullException.ThrowIfNull(mapKey);

    return Sub.Create<TMsg>(key, async (dispatch, ct) =>
    {
      while (ct.IsCancellationRequested is false)
      {
        if (input.KeyAvailable)
        {
          var keyInfo = input.ReadKey(intercept: true);
          await dispatch(mapKey(keyInfo)).ConfigureAwait(false);
        }
        else
        {
          await Task.Delay(10, ct).ConfigureAwait(false);
        }
      }
    });
  }

  /// <summary>
  /// Creates a subscription that polls for terminal size changes and dispatches them.
  /// </summary>
  public static Sub<TMsg> Resize<TMsg>(
    ITerminalInput input,
    Func<TerminalSize, TMsg> mapResize,
    TimeSpan? pollInterval = null,
    string key = "elm.tui.resize"
  )
  {
    ArgumentNullException.ThrowIfNull(input);
    ArgumentNullException.ThrowIfNull(mapResize);

    var interval = pollInterval ?? TimeSpan.FromMilliseconds(100);

    return Sub.Create<TMsg>(key, async (dispatch, ct) =>
    {
      var lastSize = input.GetSize();

      while (ct.IsCancellationRequested is false)
      {
        await Task.Delay(interval, ct).ConfigureAwait(false);
        var current = input.GetSize();

        if (current != lastSize)
        {
          lastSize = current;
          await dispatch(mapResize(current)).ConfigureAwait(false);
        }
      }
    });
  }
}