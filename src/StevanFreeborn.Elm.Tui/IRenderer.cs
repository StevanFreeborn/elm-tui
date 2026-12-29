namespace StevanFreeborn.Elm.Tui;

/// <summary>
/// Abstracts the presentation backend that renders views produced by an <see cref="IElmProgram{TModel, TMsg, TView}"/>.
/// </summary>
/// <typeparam name="TView">The view representation type.</typeparam>
public interface IRenderer<in TView>
{
  /// <summary>
  /// Initializes the rendering session, invokes <paramref name="appLoop"/> with a render callback,
  /// and cleans up the terminal when the loop completes.
  /// </summary>
  Task RunAsync(
    Func<Func<TView, ValueTask>, CancellationToken, Task> appLoop,
    CancellationToken cancellationToken
  );
}