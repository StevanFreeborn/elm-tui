using System.Diagnostics.CodeAnalysis;
using System.Threading.Channels;

namespace StevanFreeborn.Elm.Tui;

/// <summary>
/// Executes an <see cref="IElmProgram{TModel, TMsg, TView}"/> using a single-threaded message loop
/// backed by <see cref="Channel{T}"/>.
/// </summary>
public static class ElmRuntime
{
  /// <summary>
  /// Runs the specified Elm program with the given renderer until <see cref="Cmd.Quit{TMsg}()"/>
  /// is returned or <paramref name="cancellationToken"/> is cancelled.
  /// </summary>
  public static Task RunAsync<TModel, TMsg, TView>(
    IElmProgram<TModel, TMsg, TView> program,
    IRenderer<TView> renderer,
    CancellationToken cancellationToken
  )
  {
    return RunAsync(program, renderer, onError: null, cancellationToken);
  }

  /// <summary>
  /// Runs the specified Elm program with the given renderer until <see cref="Cmd.Quit{TMsg}()"/>
  /// is returned or <paramref name="cancellationToken"/> is cancelled.
  /// </summary>
  [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Background effect and subscription exceptions are routed to onError.")]
  public static Task RunAsync<TModel, TMsg, TView>(
    IElmProgram<TModel, TMsg, TView> program,
    IRenderer<TView> renderer,
    Action<Exception>? onError = null,
    CancellationToken cancellationToken = default
  )
  {
    ArgumentNullException.ThrowIfNull(program);
    ArgumentNullException.ThrowIfNull(renderer);

    return renderer.RunAsync(async (render, ct) =>
    {
      using var runtimeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
      var runtimeToken = runtimeCts.Token;

      var channel = Channel.CreateUnbounded<TMsg>(new UnboundedChannelOptions
      {
        SingleReader = true,
        SingleWriter = false,
      });

      ValueTask Dispatch(TMsg msg)
      {
        if (runtimeToken.IsCancellationRequested is false)
        {
          channel.Writer.TryWrite(msg);
        }

        return ValueTask.CompletedTask;
      }

      var activeSubs = new Dictionary<string, (CancellationTokenSource Cts, Task Task)>(StringComparer.Ordinal);
      var pendingEffects = new List<Task>();

      void StartCommand(Cmd<TMsg> cmd)
      {
        if (cmd.IsQuit)
        {
          runtimeCts.Cancel();
          channel.Writer.TryComplete();
          return;
        }

        if (cmd.Effects.IsEmpty)
        {
          return;
        }

        pendingEffects.RemoveAll(static t => t.IsCompleted);

        var task = Task.Run(async () =>
        {
          try
          {
            await cmd.ExecuteAsync(Dispatch, runtimeToken).ConfigureAwait(false);
          }
          catch (OperationCanceledException)
          {
            // Expected on shutdown.
          }
          catch (Exception ex)
          {
            onError?.Invoke(ex);
          }
        }, CancellationToken.None);

        pendingEffects.Add(task);
      }

      async Task SyncSubscriptionsAsync(Sub<TMsg> desired)
      {
        var desiredKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in desired.Entries)
        {
          desiredKeys.Add(entry.Key);

          if (activeSubs.ContainsKey(entry.Key) is false)
          {
            var subCts = CancellationTokenSource.CreateLinkedTokenSource(runtimeToken);
            var capturedEntry = entry;
            var subTask = Task.Run(async () =>
            {
              try
              {
                await capturedEntry.RunAsync(Dispatch, subCts.Token).ConfigureAwait(false);
              }
              catch (OperationCanceledException)
              {
                // Expected when subscription is stopped.
              }
              catch (Exception ex)
              {
                onError?.Invoke(ex);
              }
            }, CancellationToken.None);

            activeSubs[entry.Key] = (subCts, subTask);
          }
        }

        var toStop = activeSubs.Keys.Where(k => desiredKeys.Contains(k) is false).ToList();

        foreach (var key in toStop)
        {
          var (subCts, subTask) = activeSubs[key];

          activeSubs.Remove(key);

          await subCts.CancelAsync().ConfigureAwait(false);

          try
          {
            await subTask.ConfigureAwait(false);
          }
          catch (OperationCanceledException)
          {
            // Expected.
          }
          finally
          {
            subCts.Dispose();
          }
        }
      }

      try
      {
        var (model, initCmd) = program.Init();
        await render(program.View(model)).ConfigureAwait(false);
        await SyncSubscriptionsAsync(program.Subscriptions(model)).ConfigureAwait(false);
        StartCommand(initCmd);

        while (runtimeToken.IsCancellationRequested is false)
        {
          TMsg msg;

          try
          {
            if (await channel.Reader.WaitToReadAsync(runtimeToken).ConfigureAwait(false) is false)
            {
              break;
            }

            if (channel.Reader.TryRead(out msg!) is false)
            {
              continue;
            }
          }
          catch (OperationCanceledException)
          {
            break;
          }

          var (nextModel, nextCmd) = program.Update(model, msg);
          var modelChanged = EqualityComparer<TModel>.Default.Equals(model, nextModel) is false;
          model = nextModel;

          if (modelChanged)
          {
            await render(program.View(model)).ConfigureAwait(false);
            await SyncSubscriptionsAsync(program.Subscriptions(model)).ConfigureAwait(false);
          }

          StartCommand(nextCmd);
        }
      }
      finally
      {
        await runtimeCts.CancelAsync().ConfigureAwait(false);
        channel.Writer.TryComplete();

        foreach (var (_, (subCts, subTask)) in activeSubs)
        {
          await subCts.CancelAsync().ConfigureAwait(false);

          try
          {
            await subTask.ConfigureAwait(false);
          }
          catch (OperationCanceledException)
          {
            // Expected.
          }
          finally
          {
            subCts.Dispose();
          }
        }

        activeSubs.Clear();

        if (pendingEffects.Count > 0)
        {
          try
          {
            await Task.WhenAll(pendingEffects).ConfigureAwait(false);
          }
          catch (OperationCanceledException)
          {
            // Expected.
          }
        }
      }
    }, cancellationToken);
  }
}