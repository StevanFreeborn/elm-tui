using Microsoft.Extensions.Hosting;

namespace StevanFreeborn.Elm.Tui.Hosting;

/// <summary>
/// Hosts an <see cref="IElmProgram{TModel, TMsg, TView}"/> inside the .NET Generic Host lifecycle.
/// Stops the host when the Elm program exits cleanly, and cancels the program when the host shuts down.
/// </summary>
/// <typeparam name="TModel">The immutable application state type.</typeparam>
/// <typeparam name="TMsg">The message type.</typeparam>
/// <typeparam name="TView">The view representation produced for the renderer.</typeparam>
public sealed class ElmHostedService<TModel, TMsg, TView>(
  IElmProgram<TModel, TMsg, TView> program,
  IRenderer<TView> renderer,
  IHostApplicationLifetime lifetime
) : BackgroundService
{
  /// <inheritdoc />
  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    try
    {
      await ElmRuntime.RunAsync(program, renderer, stoppingToken).ConfigureAwait(false);
    }
    finally
    {
      lifetime.StopApplication();
    }
  }
}