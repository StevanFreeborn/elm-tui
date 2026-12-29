using System.Collections.Immutable;

namespace StevanFreeborn.Elm.Tui;

/// <summary>
/// Represents an asynchronous side effect produced by <c>Init</c> or <c>Update</c>
/// that may dispatch zero or more messages back into the Elm runtime.
/// </summary>
/// <typeparam name="TMsg">The message type.</typeparam>
public sealed class Cmd<TMsg>
{
  internal ImmutableArray<Func<Func<TMsg, ValueTask>, CancellationToken, Task>> Effects { get; }

  internal Cmd(
    ImmutableArray<Func<Func<TMsg, ValueTask>, CancellationToken, Task>> effects,
    bool isQuit = false
  )
  {
    Effects = effects;
    IsQuit = isQuit;
  }

  /// <summary>
  /// Gets a value indicating whether this command signals the runtime to terminate.
  /// </summary>
  public bool IsQuit { get; }

  /// <summary>
  /// Transforms all messages dispatched by this command into another message type.
  /// </summary>
  public Cmd<TTarget> Map<TTarget>(Func<TMsg, TTarget> mapper)
  {
    ArgumentNullException.ThrowIfNull(mapper);

    var mapped = ImmutableArray.CreateBuilder<Func<Func<TTarget, ValueTask>, CancellationToken, Task>>(Effects.Length);

    foreach (var effect in Effects)
    {
      mapped.Add((dispatch, ct) => effect(msg => dispatch(mapper(msg)), ct));
    }

    return new Cmd<TTarget>(mapped.MoveToImmutable(), IsQuit);
  }

  /// <summary>
  /// Executes all effects in this command.
  /// </summary>
  public Task ExecuteAsync(Func<TMsg, ValueTask> dispatch, CancellationToken cancellationToken)
  {
    ArgumentNullException.ThrowIfNull(dispatch);

    if (Effects.IsEmpty)
    {
      return Task.CompletedTask;
    }

    if (Effects.Length is 1)
    {
      return Effects[0](dispatch, cancellationToken);
    }

    var tasks = new Task[Effects.Length];
    for (var i = 0; i < Effects.Length; i++)
    {
      tasks[i] = Effects[i](dispatch, cancellationToken);
    }

    return Task.WhenAll(tasks);
  }
}

/// <summary>
/// Factory methods for creating <see cref="Cmd{TMsg}"/> instances.
/// </summary>
public static class Cmd
{
  /// <summary>
  /// Creates a command that performs no side effects.
  /// </summary>
  public static Cmd<TMsg> None<TMsg>() => new([]);

  /// <summary>
  /// Creates a command that instructs the runtime to exit cleanly.
  /// </summary>
  public static Cmd<TMsg> Quit<TMsg>() => new([], isQuit: true);

  /// <summary>
  /// Creates a command that immediately dispatches a single message.
  /// </summary>
  public static Cmd<TMsg> OfMsg<TMsg>(TMsg message) =>
    new([async (dispatch, _) => await dispatch(message).ConfigureAwait(false)]);

  /// <summary>
  /// Creates a command from an asynchronous task that returns a message to dispatch.
  /// </summary>
  public static Cmd<TMsg> OfTask<TMsg>(Func<CancellationToken, Task<TMsg>> taskFactory)
  {
    ArgumentNullException.ThrowIfNull(taskFactory);

    return new([async (dispatch, ct) =>
    {
      var msg = await taskFactory(ct).ConfigureAwait(false);
      await dispatch(msg).ConfigureAwait(false);
    }]);
  }

  /// <summary>
  /// Creates a command from an arbitrary asynchronous effect that may dispatch zero or more messages.
  /// </summary>
  public static Cmd<TMsg> OfEffect<TMsg>(Func<Func<TMsg, ValueTask>, CancellationToken, Task> effect)
  {
    ArgumentNullException.ThrowIfNull(effect);

    return new([effect]);
  }

  /// <summary>
  /// Combines multiple commands so their effects execute concurrently.
  /// </summary>
  public static Cmd<TMsg> Batch<TMsg>(params Cmd<TMsg>[] commands)
  {
    ArgumentNullException.ThrowIfNull(commands);

    var builder = ImmutableArray.CreateBuilder<Func<Func<TMsg, ValueTask>, CancellationToken, Task>>();
    var isQuit = false;

    foreach (var cmd in commands)
    {
      if (cmd is null)
      {
        continue;
      }

      if (cmd.IsQuit)
      {
        isQuit = true;
      }

      builder.AddRange(cmd.Effects);
    }

    return new(builder.ToImmutable(), isQuit);
  }
}