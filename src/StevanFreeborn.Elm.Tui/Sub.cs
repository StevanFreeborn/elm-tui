using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace StevanFreeborn.Elm.Tui;

/// <summary>
/// Represents a single keyed long-lived subscription entry.
/// </summary>
/// <typeparam name="TMsg">The message type.</typeparam>
public sealed record SubEntry<TMsg>(
  string Key,
  Func<Func<TMsg, ValueTask>, CancellationToken, Task> RunAsync
);

/// <summary>
/// Represents a set of keyed long-lived subscriptions (e.g., keyboard input, timers, live streams).
/// </summary>
/// <typeparam name="TMsg">The message type.</typeparam>
[SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "Sub is the canonical Elm Architecture term for subscriptions.")]
public sealed class Sub<TMsg>
{
  internal Sub(ImmutableArray<SubEntry<TMsg>> entries)
  {
    Entries = entries;
  }

  /// <summary>
  /// Gets the active subscription entries.
  /// </summary>
  public ImmutableArray<SubEntry<TMsg>> Entries { get; }

  /// <summary>
  /// Transforms all messages dispatched by this subscription into another message type.
  /// </summary>
  public Sub<TTarget> Map<TTarget>(Func<TMsg, TTarget> mapper)
  {
    ArgumentNullException.ThrowIfNull(mapper);

    var mapped = ImmutableArray.CreateBuilder<SubEntry<TTarget>>(Entries.Length);

    foreach (var entry in Entries)
    {
      var captured = entry;

      mapped.Add(new SubEntry<TTarget>(
        captured.Key,
        (dispatch, ct) => captured.RunAsync(msg => dispatch(mapper(msg)), ct))
      );
    }

    return new Sub<TTarget>(mapped.MoveToImmutable());
  }
}

/// <summary>
/// Factory methods for creating <see cref="Sub{TMsg}"/> instances.
/// </summary>
[SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "Sub is the canonical Elm Architecture term for subscriptions.")]
public static class Sub
{
  /// <summary>
  /// Creates an empty subscription set.
  /// </summary>
  public static Sub<TMsg> None<TMsg>() => new([]);

  /// <summary>
  /// Creates a subscription with a unique key and runner function.
  /// </summary>
  public static Sub<TMsg> Create<TMsg>(string key, Func<Func<TMsg, ValueTask>, CancellationToken, Task> runAsync)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(key);
    ArgumentNullException.ThrowIfNull(runAsync);

    return new([new SubEntry<TMsg>(key, runAsync)]);
  }

  /// <summary>
  /// Combines multiple subscriptions into a single subscription set.
  /// </summary>
  public static Sub<TMsg> Batch<TMsg>(params Sub<TMsg>[] subscriptions)
  {
    ArgumentNullException.ThrowIfNull(subscriptions);

    var builder = ImmutableArray.CreateBuilder<SubEntry<TMsg>>();

    foreach (var sub in subscriptions)
    {
      if (sub is not null)
      {
        builder.AddRange(sub.Entries);
      }
    }

    return new(builder.ToImmutable());
  }
}